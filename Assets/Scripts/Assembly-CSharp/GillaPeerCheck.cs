// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Peer passes: in the shipped game the sign-in server gave every player a small signed pass (who
// they are on Photon and PlayFab, when it was issued and runs out, whether the device was attested),
// players showed theirs to each other, and a player whose pass didn't check out (bad signature,
// someone else's, run out, not attested) had their RPCs ignored and their things hidden here.
//
// Restored project ("like the original project, no auth"): there is no sign-in server, so nobody has
// a pass and there is no key to check one with. The checking code is all here (parsing, RSA/SHA-256
// signature, verdicts), but Enforcing is off: nobody is ignored, nothing is hidden, everyone counts
// as proven. Nothing calls Ensure in this build.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using Fusion;

public class GillaPeerCheck : MonoBehaviour
{
    [System.Flags]
    public enum Flags : byte
    {
        Attested = 1,
        Dev = 2,
        Tee = 4,
        Advanced = 8
    }

    public enum Verdict : byte
    {
        Unknown,
        Ok,
        None,
        Malformed,
        BadSignature,
        NotTheirs,
        Expired,
        NotAttested,
        Revoked
    }

    public struct Pass
    {
        public byte version;
        public Flags flags;
        public uint issued;    // seconds since 1970, by the issuer's clock
        public uint expires;
        public string uid;     // Photon user ID
        public string playFabId;
    }

    // Off in this build: no pass issuer, no key (see the top).
    private const bool EnforceInThisBuild = false;
    // The issuer's RSA public modulus (hex). None in this build.
    private const string GillaKeyHex = "";
    private const float Grace = 10f;     // a new player has this long to show a pass
    private const float LookEvery = 0.5f;
    private const int Version = 1;

    // ASN.1 DigestInfo for SHA-256 (PKCS#1 v1.5 signatures).
    private static readonly byte[] DigestInfo = {
        0x30, 0x31, 0x30, 0x0d, 0x06, 0x09, 0x60, 0x86, 0x48, 0x01, 0x65, 0x03, 0x04, 0x02, 0x01, 0x05, 0x00, 0x04, 0x20
    };

    private static BigInteger gillaKey;
    private static bool gillaKeyRead;
    private static int selfTest;
    private static Pass own;
    private static bool ownGood;
    private static long clockOffset;
    private static readonly Dictionary<PlayerRef, Verdict> decided = new Dictionary<PlayerRef, Verdict>();
    private static readonly Dictionary<PlayerRef, float> firstSeen = new Dictionary<PlayerRef, float>();
    private static readonly HashSet<PlayerRef> apeless = new HashSet<PlayerRef>();
    private static GillaPeerCheck instance;

    private readonly List<NetworkObject> objects = new List<NetworkObject>();
    private readonly HashSet<NetworkObject> hidden = new HashSet<NetworkObject>();
    private readonly List<Renderer> offRenderers = new List<Renderer>();
    private readonly List<Collider> offColliders = new List<Collider>();
    private readonly List<AudioSource> offAudio = new List<AudioSource>();
    private readonly List<Renderer> renderers = new List<Renderer>();
    private readonly List<Collider> colliders = new List<Collider>();
    private readonly List<AudioSource> sources = new List<AudioSource>();
    private readonly List<NetworkObject> gone = new List<NetworkObject>();
    private float nextLook;
    private NetworkRunner lookedIn;

    // Pass layout: version, flags, issued (4, big-endian), expires (4), uid length + uid (UTF-8),
    // PlayFab ID length + ID, then the signature over everything before it.
    public static bool Parse(byte[] data, int length, out Pass pass, out int signedLength)
    {
        pass = default(Pass);
        signedLength = 0;
        if (data == null) return false;
        if (length > data.Length) length = data.Length;
        int at = 0;
        if (length < 12) return false;
        pass.version = data[at++];
        if (pass.version != Version) return false;
        pass.flags = (Flags)data[at++];
        pass.issued = U32(data, at); at += 4;
        pass.expires = U32(data, at); at += 4;
        int uidLength = data[at++];
        if (uidLength == 0 || at + uidLength >= length) return false;
        pass.uid = Text(data, at, uidLength); at += uidLength;
        int pfLength = data[at++];
        if (at + pfLength > length) return false;
        pass.playFabId = Text(data, at, pfLength); at += pfLength;
        if (pass.uid == null || pass.playFabId == null) return false;
        if (pass.expires <= pass.issued) return false;
        signedLength = at;
        int sig = length - at;
        return sig >= 64 && sig <= 512;
    }

    private static uint U32(byte[] d, int at)
    {
        return (uint)(d[at] << 24 | d[at + 1] << 16 | d[at + 2] << 8 | d[at + 3]);
    }

    private static string Text(byte[] data, int from, int count)
    {
        try
        {
            string s = Encoding.UTF8.GetString(data, from, count);
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsControl(s[i])) return null;
            }
            return s;
        }
        catch (Exception)
        {
            return null;
        }
    }

    // What a pass says about the player who showed it. now: ms since 1970.
    public static Verdict Check(byte[] data, int length, string photonUserId, long now)
    {
        if (data == null || length <= 0) return Verdict.None;
        Pass pass;
        int signedLength;
        if (!Parse(data, length, out pass, out signedLength)) return Verdict.Malformed;
        BigInteger modulus = PassModulus;
        if (modulus.IsZero) return Verdict.Unknown;   // nothing to check it with here
        if (!SignatureGood(data, length, signedLength, modulus)) return Verdict.BadSignature;
        if (!string.IsNullOrEmpty(photonUserId) && pass.uid != photonUserId) return Verdict.NotTheirs;
        if ((long)pass.expires * 1000L <= now) return Verdict.Expired;
        if ((pass.flags & Flags.Attested) == 0) return Verdict.NotAttested;
        return Verdict.Ok;
    }

    private static bool SignatureGood(byte[] data, int length, int signedLength, BigInteger modulus)
    {
        byte[] hash;
        using (SHA256 sha = SHA256.Create())
        {
            hash = sha.ComputeHash(data, 0, signedLength);
        }
        byte[] sig = new byte[length - signedLength];
        Buffer.BlockCopy(data, signedLength, sig, 0, sig.Length);
        return Rsa(modulus, hash, sig, 0);
    }

    // RSASSA-PKCS1-v1_5 with SHA-256, public exponent 65537.
    private static bool Rsa(BigInteger modulus, byte[] hash, byte[] sig, int at)
    {
        if (modulus.Sign <= 0 || hash == null || hash.Length != 32 || sig == null) return false;
        byte[] mod = modulus.ToByteArray();   // little-endian, maybe a sign byte
        int k = mod.Length;
        if (k > 1 && mod[k - 1] == 0) k--;
        int sigLength = sig.Length - at;
        if (sigLength != k) return false;
        BigInteger s = FromBigEndian(sig, at, sigLength);
        if (s >= modulus) return false;
        BigInteger m = BigInteger.ModPow(s, 65537, modulus);
        byte[] em = ToBigEndian(m, k);
        int padEnd = k - DigestInfo.Length - hash.Length - 1;
        if (padEnd < 10) return false;
        int bad = em[0] | (em[1] ^ 0x01);
        for (int i = 2; i < padEnd; i++) bad |= em[i] ^ 0xFF;
        bad |= em[padEnd];
        for (int i = 0; i < DigestInfo.Length; i++) bad |= em[padEnd + 1 + i] ^ DigestInfo[i];
        int h = padEnd + 1 + DigestInfo.Length;
        for (int i = 0; i < hash.Length; i++) bad |= em[h + i] ^ hash[i];
        return bad == 0;
    }

    private static BigInteger FromBigEndian(byte[] b, int at, int count)
    {
        byte[] le = new byte[count + 1];   // last byte 0: never negative
        for (int i = 0; i < count; i++) le[i] = b[at + count - 1 - i];
        return new BigInteger(le);
    }

    private static byte[] ToBigEndian(BigInteger v, int k)
    {
        byte[] le = v.ToByteArray();
        byte[] be = new byte[k];
        for (int i = 0; i < k && i < le.Length; i++) be[k - 1 - i] = le[i];
        return be;
    }

    private static BigInteger FromHex(string hex)
    {
        byte[] b = HexBytes(hex);
        if (b == null || b.Length == 0) return BigInteger.Zero;
        return FromBigEndian(b, 0, b.Length);
    }

    private static byte[] HexBytes(string hex)
    {
        if (string.IsNullOrEmpty(hex)) return new byte[0];
        hex = hex.Trim();
        if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) hex = hex.Substring(2);
        if ((hex.Length & 1) == 1) hex = "0" + hex;
        byte[] b = new byte[hex.Length / 2];
        for (int i = 0; i < b.Length; i++)
        {
            if (!byte.TryParse(hex.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b[i])) return null;
        }
        return b;
    }

    private static BigInteger GillaKey
    {
        get
        {
            if (!gillaKeyRead)
            {
                gillaKeyRead = true;
                gillaKey = FromHex(GillaKeyHex);
            }
            return gillaKey;
        }
    }

    private static BigInteger PassModulus { get { return GillaKey; } }

    // Checks the checker: signs a pass with a fresh key and sees Rsa agree (and disagree once it's
    // spoiled). Slow (makes a key), so only when asked. Remembers the answer.
    public static bool SelfTest()
    {
        if (selfTest != 0) return selfTest > 0;
        try
        {
            using (RSA rsa = RSA.Create())
            {
                rsa.KeySize = 1024;
                RSAParameters p = rsa.ExportParameters(false);
                BigInteger modulus = FromBigEndian(p.Modulus, 0, p.Modulus.Length);
                byte[] body = Encoding.UTF8.GetBytes("gilla pass self test");
                byte[] hash;
                using (SHA256 sha = SHA256.Create()) hash = sha.ComputeHash(body);
                byte[] sig = rsa.SignHash(hash, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                bool good = Rsa(modulus, hash, sig, 0);
                hash[0] ^= 1;
                bool spoiled = Rsa(modulus, hash, sig, 0);
                selfTest = good && !spoiled ? 1 : -1;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaPeerCheck] self test couldn't run: " + e.Message);
            selfTest = -1;
        }
        return selfTest > 0;
    }

    // Our own pass, as the sign-in server handed it over (never, in this build).
    public static void OwnPass(byte[] pass)
    {
        Pass p;
        int signedLength;
        ownGood = false;
        if (pass == null || !Parse(pass, pass.Length, out p, out signedLength)) return;
        own = p;
        long local = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        long issued = (long)p.issued * 1000L;
        clockOffset = Math.Abs(issued - local) > 60000L ? issued - local : 0L;
        ownGood = !PassModulus.IsZero && SignatureGood(pass, pass.Length, signedLength, PassModulus) && !Ended(p.expires);
    }

    // Now (ms since 1970) as the server sees it: PlayFab's clock when GillaModeration has it.
    public static long ServerNow
    {
        get
        {
            if (GillaModeration.ClockSynced) return GillaModeration.ServerNowMs;
            return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + clockOffset;
        }
    }

    public static bool OwnGood { get { return ownGood; } }

    public static bool Ended(uint expires)
    {
        return (long)expires * 1000L <= ServerNow;
    }

    public static bool Enforcing
    {
        get { return EnforceInThisBuild && !PassModulus.IsZero && ownGood; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetAll()
    {
        decided.Clear();
        firstSeen.Clear();
        apeless.Clear();
        own = default(Pass);
        ownGood = false;
        clockOffset = 0;
        instance = null;
    }

    // A player showed a pass (or didn't, by since): decided once it's good, or once they've had
    // their grace and it still isn't.
    public static void Saw(PlayerRef player, Verdict verdict, float since)
    {
        if (player.IsNone) return;
        float came = Came(player, since);
        if (verdict == Verdict.Ok || Time.unscaledTime - came >= Grace)
        {
            Decide(player, verdict);
        }
    }

    private static float Came(PlayerRef player, float at)
    {
        float came;
        if (firstSeen.TryGetValue(player, out came)) return came;
        firstSeen[player] = at;
        return at;
    }

    private static void Decide(PlayerRef player, Verdict verdict)
    {
        Verdict was;
        if (decided.TryGetValue(player, out was) && was == verdict) return;
        decided[player] = verdict;
        if (verdict != Verdict.Ok && verdict != Verdict.Unknown)
        {
            Debug.Log("[GillaPeerCheck] player " + player.PlayerId + "'s pass: " + verdict + (Enforcing ? " (ignored)" : " (not enforced)"));
        }
    }

    public static void Left(PlayerRef player)
    {
        decided.Remove(player);
        firstSeen.Remove(player);
        apeless.Remove(player);
    }

    public static Verdict Of(PlayerRef player)
    {
        Verdict v;
        return decided.TryGetValue(player, out v) ? v : Verdict.Unknown;
    }

    public static bool Ignored(PlayerRef player)
    {
        if (!Enforcing || player.IsNone) return false;
        Verdict v = Of(player);
        return v != Verdict.Ok && v != Verdict.Unknown;
    }

    public static bool Ignored(RpcInfo info)
    {
        if (info.IsInvokeLocal) return false;
        return Ignored(info.Source);
    }

    public static bool Proven(PlayerRef player)
    {
        return !Enforcing || Of(player) == Verdict.Ok;
    }

    private static PlayerRef MasterOf(NetworkRunner runner)
    {
        return GillaNetGuard.Master(runner);
    }

    public static void Ensure()
    {
        if (instance != null) return;
        GameObject go = new GameObject("GillaPeerCheck");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GillaPeerCheck>();
    }

    private void LateUpdate()
    {
        if (!Enforcing)
        {
            if (hidden.Count > 0 || offRenderers.Count > 0 || offColliders.Count > 0 || offAudio.Count > 0) ShowAgain(true);
            return;
        }
        if (Time.unscaledTime < nextLook) return;
        nextLook = Time.unscaledTime + LookEvery;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        if (runner != lookedIn)
        {
            ShowAgain(true);
            lookedIn = runner;
        }
        if (runner != null && runner.IsRunning) Look(runner);
    }

    // Hides what ignored players own (never the master's room things, never yours), and shows again
    // what's no longer theirs or no longer ignored.
    private void Look(NetworkRunner runner)
    {
        objects.Clear();
        runner.GetAllNetworkObjects(objects);
        PlayerRef master = MasterOf(runner);
        for (int i = 0; i < objects.Count; i++)
        {
            NetworkObject o = objects[i];
            if (o == null || !o.IsValid) continue;
            PlayerRef by = o.StateAuthority;
            if (by == runner.LocalPlayer || by == master) continue;
            if (Ignored(by)) KeepHidden(o);
        }
        gone.Clear();
        foreach (NetworkObject o in hidden)
        {
            if (o == null || !o.IsValid || !Ignored(o.StateAuthority)) gone.Add(o);
        }
        for (int i = 0; i < gone.Count; i++) hidden.Remove(gone[i]);
        if (gone.Count > 0) ShowAgain(false);
    }

    private void KeepHidden(NetworkObject o)
    {
        hidden.Add(o);
        renderers.Clear();
        colliders.Clear();
        sources.Clear();
        o.GetComponentsInChildren(true, renderers);
        o.GetComponentsInChildren(true, colliders);
        o.GetComponentsInChildren(true, sources);
        for (int i = 0; i < renderers.Count; i++)
        {
            if (renderers[i].enabled) { renderers[i].enabled = false; offRenderers.Add(renderers[i]); }
        }
        for (int i = 0; i < colliders.Count; i++)
        {
            if (colliders[i].enabled) { colliders[i].enabled = false; offColliders.Add(colliders[i]); }
        }
        for (int i = 0; i < sources.Count; i++)
        {
            if (sources[i].enabled) { sources[i].enabled = false; offAudio.Add(sources[i]); }
        }
    }

    private void ShowAgain(bool all)
    {
        if (all) hidden.Clear();
        offRenderers.RemoveAll(r =>
        {
            if (r == null) return true;
            if (!all && UnderHidden(r.transform)) return false;
            r.enabled = true;
            return true;
        });
        offColliders.RemoveAll(c =>
        {
            if (c == null) return true;
            if (!all && UnderHidden(c.transform)) return false;
            c.enabled = true;
            return true;
        });
        offAudio.RemoveAll(a =>
        {
            if (a == null) return true;
            if (!all && UnderHidden(a.transform)) return false;
            a.enabled = true;
            return true;
        });
    }

    private bool UnderHidden(Transform t)
    {
        NetworkObject o = t != null ? t.GetComponentInParent<NetworkObject>() : null;
        return o != null && hidden.Contains(o);
    }
}

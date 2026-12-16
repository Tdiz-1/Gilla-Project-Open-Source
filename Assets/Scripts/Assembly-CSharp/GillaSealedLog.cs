// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// In the shipped game's release builds every log line went out sealed: encrypted with a random key made
// for this run, and that key went out (now and then, as a header line) encrypted with the developer's
// RSA public key, so only the developer could read a player's logcat. Silent swallowed everything.
//
// Restored project: there is no developer key (the shipped build's modulus isn't in its metadata), and
// logs should stay readable for testing, so Install changes nothing: Unity's own log handler stays.
// Seal / Emit are real and would work with a key.
using System;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

internal sealed class GillaSealedLog : ILogHandler
{
    // The developer's RSA public key (hex modulus). None in this build: logs stay plain.
    private const string ModulusHex = "";
    private static readonly byte[] Exponent = { 0x01, 0x00, 0x01 };
    private const int LinesPerHeader = 200;
    private const float SecondsPerHeader = 60f;

    private readonly ILogHandler inner;
    // This run's key (made by Make; only its RSA-sealed copy, the header, goes out).
    private static byte[] runKey;
    private readonly string header;
    private readonly RandomNumberGenerator random;
    private int sinceHeader;
    private float headerAt;
    private readonly object gate = new object();
    private static readonly Stopwatch clock;

    static GillaSealedLog()
    {
        clock = Stopwatch.StartNew();
    }

    private GillaSealedLog(ILogHandler inner, string header)
    {
        this.inner = inner;
        this.header = header;
        random = RandomNumberGenerator.Create();
        sinceHeader = LinesPerHeader;   // the header goes out before the first line
    }

    public static void Install()
    {
        ILogHandler current = Debug.unityLogger.logHandler;
        if (current is GillaSealedLog) return;
        GillaSealedLog made = Make(current);
        if (made == null) return;   // always, in this build: no key, logs stay readable
        Debug.unityLogger.logHandler = made;
    }

    private static GillaSealedLog Make(ILogHandler inner)
    {
        if (inner == null || string.IsNullOrEmpty(ModulusHex)) return null;
        byte[] modulusBytes = FromHex(ModulusHex);
        if (modulusBytes == null || modulusBytes.Length < 128) return null;
        byte[] key = new byte[32];
        using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(key);
        // RSA PKCS#1 v1.5 encryption of the run key, by hand (no RSA provider is needed).
        int k = modulusBytes.Length;
        byte[] em = new byte[k];
        em[0] = 0;
        em[1] = 2;
        byte[] pad = new byte[k - 3 - key.Length];
        using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
        {
            rng.GetBytes(pad);
            byte[] one = new byte[1];
            for (int i = 0; i < pad.Length; i++)
            {
                while (pad[i] == 0)
                {
                    rng.GetBytes(one);
                    pad[i] = one[0];
                }
            }
        }
        Buffer.BlockCopy(pad, 0, em, 2, pad.Length);
        em[2 + pad.Length] = 0;
        Buffer.BlockCopy(key, 0, em, 3 + pad.Length, key.Length);
        BigInteger m = Big(em);
        BigInteger n = Big(modulusBytes);
        BigInteger e = Big(Exponent);
        BigInteger c = BigInteger.ModPow(m, e, n);
        byte[] le = c.ToByteArray();
        StringBuilder hex = new StringBuilder(k * 2);
        for (int i = k - 1; i >= 0; i--) hex.Append((i < le.Length ? le[i] : (byte)0).ToString("x2", CultureInfo.InvariantCulture));
        runKey = key;
        return new GillaSealedLog(inner, "GILLA-SEALED-LOG 1 " + hex);
    }

    public void LogFormat(LogType logType, Object context, string format, params object[] args)
    {
        string line;
        try { line = args == null || args.Length == 0 ? format : string.Format(format, args); }
        catch (FormatException) { line = format; }
        Emit(logType, context, line);
    }

    public void LogException(Exception exception, Object context)
    {
        Emit(LogType.Exception, context, exception != null ? exception.ToString() : "null exception");
    }

    private void Emit(LogType type, Object context, string line)
    {
        lock (gate)
        {
            float now = (float)clock.Elapsed.TotalSeconds;
            if (sinceHeader >= LinesPerHeader || now - headerAt >= SecondsPerHeader)
            {
                inner.LogFormat(LogType.Log, null, "{0}", header);
                sinceHeader = 0;
                headerAt = now;
            }
            sinceHeader++;
            inner.LogFormat(type, context, "{0}", Seal(line));
        }
    }

    // AES-256-CBC with a fresh IV per line: "~" + base64(iv + cipher).
    private string Seal(string line)
    {
        byte[] plain = Encoding.UTF8.GetBytes(line ?? "");
        byte[] iv = new byte[16];
        random.GetBytes(iv);
        using (Aes aes = Aes.Create())
        {
            aes.Key = runKey;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            using (ICryptoTransform enc = aes.CreateEncryptor())
            {
                byte[] cipher = enc.TransformFinalBlock(plain, 0, plain.Length);
                byte[] all = new byte[iv.Length + cipher.Length];
                Buffer.BlockCopy(iv, 0, all, 0, iv.Length);
                Buffer.BlockCopy(cipher, 0, all, iv.Length, cipher.Length);
                return "~" + Convert.ToBase64String(all);
            }
        }
    }

    private static byte[] FromHex(string hex)
    {
        if (string.IsNullOrEmpty(hex)) return null;
        hex = hex.Trim();
        if ((hex.Length & 1) == 1) hex = "0" + hex;
        byte[] b = new byte[hex.Length / 2];
        for (int i = 0; i < b.Length; i++)
        {
            if (!byte.TryParse(hex.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b[i])) return null;
        }
        return b;
    }

    // Big-endian unsigned bytes to a BigInteger.
    private static BigInteger Big(byte[] be)
    {
        byte[] le = new byte[be.Length + 1];
        for (int i = 0; i < be.Length; i++) le[i] = be[be.Length - 1 - i];
        return new BigInteger(le);
    }

    // Swallows everything (the shipped build's release fallback). Not installed in this build.
    private sealed class Silent : ILogHandler
    {
        public void LogFormat(LogType logType, Object context, string format, params object[] args)
        {
        }

        public void LogException(Exception exception, Object context)
        {
        }
    }
}

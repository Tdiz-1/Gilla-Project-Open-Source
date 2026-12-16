// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
//
// In the shipped game (builds from 473132 on) the map and most of the content were NOT in the player's
// own data: they were two AssetBundles stored uncompressed inside the APK, assets/gilla/main.bundle (the
// map) and assets/gilla/content.bundle (everything loaded by name, which older builds kept in Resources),
// encrypted with ChaCha20. The key came from the auth server (ShiftAuth.RequestContentKey, wrapped with
// the session secret) and was kept in the Android key store (GillaContentKeyCache) for next time. This
// found the bundles in the APK's zip directory, read them through a decrypting stream (MapStream, with
// GillaChaCha), and gave the game Load / LoadAsync / LoadAll by name over the content bundle.
//
// Restored project: its map (Assets/Scenes) and its content (Assets/Resources) came from build 462973,
// where nothing was encrypted, so they are built into the player as usual and nothing here needs a key.
// With no packed bundle in the APK (always, for a build of this project) the map and the content count
// as Open at once and Load / LoadAsync / LoadAll are Resources.Load / LoadAsync / LoadAll. The packed
// path is kept (zip lookup, ChaCha20 stream, the name index) and would work with a key; there is no
// server to ask for one here (ShiftAuth answers "off"), so a packed bundle without a kept key fails
// cleanly instead of hanging.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

public static class GillaContent
{
    public enum State
    {
        None,
        Opening,
        Open,
        Failed
    }

    public enum KeyState
    {
        None,
        Waiting,
        Asking,
        Have,
        Failed
    }

    // Where the shipped build packed them inside the APK.
    public static readonly string MapEntry = "assets/gilla/main.bundle";
    public static readonly string ContentEntry = "assets/gilla/content.bundle";

    public static State Map { get; private set; }
    public static string MapProblem { get; private set; }
    public static State Content { get; private set; }
    public static string ContentProblem { get; private set; }
    public static KeyState Keying { get; private set; }
    public static string KeyProblem { get; private set; }
    public static bool KeyPending { get { return Keying == KeyState.Waiting || Keying == KeyState.Asking; } }
    // Where the key came from ("kept", "server", or why none was needed).
    public static string KeyFrom { get; private set; }

    private static uint[] buildKey = new uint[8];
    private static uint[] buildNonce = new uint[3];
    private static bool keptTried;
    private static AssetBundle mapBundle;
    private static AssetBundle contentBundle;
    private static MapStream mapStream;
    private static MapStream contentStream;
    // Content names by key (see Key) -> the bundle's asset paths.
    private static Dictionary<string, List<string>> named;
    private static int contentFailures;
    private static int failures;
    private static string buildTag;

    static GillaContent()
    {
        Map = State.None;
        Content = State.None;
        Keying = KeyState.None;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        Map = State.None;
        MapProblem = null;
        Content = State.None;
        ContentProblem = null;
        Keying = KeyState.None;
        KeyProblem = null;
        KeyFrom = null;
        buildKey = new uint[8];
        keptTried = false;
        if (mapStream != null) mapStream.Dispose();
        if (contentStream != null) contentStream.Dispose();
        mapStream = null;
        contentStream = null;
        mapBundle = null;
        contentBundle = null;
        named = null;
        contentFailures = 0;
        failures = 0;
    }

    // The nonce for one of the bundles (0: the map, 1: the content).
    public static uint[] NonceFor(uint[] nonce, uint which)
    {
        uint[] n = new uint[3];
        if (nonce != null) Array.Copy(nonce, n, Math.Min(3, nonce.Length));
        n[0] ^= which;
        return n;
    }

    // Words to the little-endian bytes GillaChaCha takes.
    private static byte[] Bytes(uint[] words)
    {
        byte[] b = new byte[words.Length * 4];
        for (int i = 0; i < words.Length; i++)
        {
            b[i * 4] = (byte)words[i];
            b[i * 4 + 1] = (byte)(words[i] >> 8);
            b[i * 4 + 2] = (byte)(words[i] >> 16);
            b[i * 4 + 3] = (byte)(words[i] >> 24);
        }
        return b;
    }

    private static bool AnyWord(uint[] words)
    {
        if (words == null) return false;
        for (int i = 0; i < words.Length; i++)
        {
            if (words[i] != 0) return true;
        }
        return false;
    }

    // What a kept key is bound to: this exact build.
    public static string BuildTag
    {
        get
        {
            if (buildTag == null)
            {
                int code = 0;
                TextAsset stamp = Resources.Load<TextAsset>("GillaBuildStamp");
                if (stamp != null)
                {
                    try
                    {
                        GillaIntegrity.Stamp s = JsonUtility.FromJson<GillaIntegrity.Stamp>(stamp.text);
                        if (s != null) code = s.code;
                    }
                    catch (Exception) { }
                }
                buildTag = Application.identifier + "/" + Application.version + "/" + code;
            }
            return buildTag;
        }
    }

    private static bool TakeKey(byte[] bytes, out string why)
    {
        why = null;
        if (bytes == null || bytes.Length != 32)
        {
            why = "the key isn't 32 bytes";
            return false;
        }
        uint[] words = new uint[8];
        for (int i = 0; i < 8; i++) words[i] = BitConverter.ToUInt32(bytes, i * 4);
        if (!AnyWord(words))
        {
            why = "the key is empty";
            return false;
        }
        buildKey = words;
        Keying = KeyState.Have;
        return true;
    }

    // The map's bundle depends on the content's: the content opens first.
    private static void OpenContentFirst()
    {
        if (Content == State.None || Content == State.Failed) OpenContent();
    }

    private static bool KeptKey()
    {
        if (keptTried) return false;
        keptTried = true;
        byte[] key;
        if (!GillaContentKeyCache.Read(BuildTag, out key)) return false;
        string why;
        if (!TakeKey(key, out why))
        {
            GillaContentKeyCache.Forget();
            return false;
        }
        KeyFrom = "kept";
        return true;
    }

    // Gets the key, if one is needed: a kept one, else the auth server's (none in this build).
    public static IEnumerator Unlock()
    {
        if (Keying == KeyState.Have) yield break;
        long at, size;
        string why;
        if (!Packed(MapEntry, out at, out size, out why) && !Packed(ContentEntry, out at, out size, out why))
        {
            Keying = KeyState.None;
            KeyFrom = "not needed: the map and content are built in";
            yield break;
        }
        if (KeptKey()) yield break;
        Keying = KeyState.Asking;
        byte[] got = null;
        why = null;
        int asks = 0;
        while (got == null && asks < 3)
        {
            asks++;
            float askAt = Time.realtimeSinceStartup;
            yield return ShiftAuth.RequestContentKey((key, problem) => { got = key; why = problem; });
            float asked = Time.realtimeSinceStartup - askAt;
            if (got != null) break;
            // No server will ever answer in this build: don't keep asking.
            if (why != null && why.Contains("no auth server")) break;
            if (asked < 2f) yield return new WaitForSecondsRealtime(2f * asks);
        }
        string bad;
        if (got != null && TakeKey(got, out bad))
        {
            KeyFrom = "server";
            GillaContentKeyCache.Write(BuildTag, got);
            yield break;
        }
        Keying = KeyState.Failed;
        KeyProblem = why ?? "no key";
        Debug.LogWarning("[GillaContent] the packed content needs a key and there is none: " + KeyProblem);
    }

    public static void OpenContent()
    {
        if (Content == State.Open || Content == State.Opening) return;
        long at, size;
        string why;
        if (!Packed(ContentEntry, out at, out size, out why))
        {
            Content = State.Open;
            named = null;
            return;
        }
        if (Keying != KeyState.Have)
        {
            FailContent(KeyProblem ?? "no key yet");
            return;
        }
        Content = State.Opening;
        try
        {
            contentStream = new MapStream(Application.dataPath, at, size, Bytes(buildKey), Bytes(NonceFor(buildNonce, 1)));
            contentBundle = AssetBundle.LoadFromStream(contentStream);
        }
        catch (Exception e)
        {
            FailContent(e.GetType().Name + ": " + e.Message);
            return;
        }
        if (contentBundle == null)
        {
            FailContent("the content bundle didn't open (wrong key?)");
            return;
        }
        named = Index(contentBundle.GetAllAssetNames());
        Content = State.Open;
        Debug.Log("[GillaContent] content open: " + named.Count + " names, " + contentStream.Report());
    }

    private static void FailContent(string why)
    {
        Content = State.Failed;
        ContentProblem = why;
        contentFailures++;
        if (contentStream != null) contentStream.Dispose();
        contentStream = null;
        contentBundle = null;
        Debug.LogWarning("[GillaContent] the content didn't open: " + why);
    }

    // Opens the map (built in here: nothing to open).
    public static IEnumerator OpenMap()
    {
        if (Map == State.Open || Map == State.Opening) yield break;
        OpenContentFirst();
        long at, size;
        string why;
        if (!Packed(MapEntry, out at, out size, out why))
        {
            Map = State.Open;
            yield break;
        }
        if (Keying != KeyState.Have)
        {
            Fail(KeyProblem ?? "no key yet");
            yield break;
        }
        Map = State.Opening;
        long length = size;
        float started = Time.realtimeSinceStartup;
        AssetBundleCreateRequest request = null;
        try
        {
            mapStream = new MapStream(Application.dataPath, at, length, Bytes(buildKey), Bytes(NonceFor(buildNonce, 0)));
            request = AssetBundle.LoadFromStreamAsync(mapStream);
        }
        catch (Exception e)
        {
            Fail(e.GetType().Name + ": " + e.Message);
            yield break;
        }
        yield return request;
        mapBundle = request.assetBundle;
        if (mapBundle == null)
        {
            Fail("the map bundle didn't open (wrong key?)");
            yield break;
        }
        Map = State.Open;
        Debug.Log("[GillaContent] map open in " + (Time.realtimeSinceStartup - started).ToString("0.0") + " s: " + MapRead);
    }

    // How the map was read.
    public static string MapRead
    {
        get
        {
            if (mapStream != null) return mapStream.Report();
            return Map == State.Open ? "built in" : "";
        }
    }

    private static void Fail(string why)
    {
        Map = State.Failed;
        MapProblem = why;
        failures++;
        if (mapStream != null) mapStream.Dispose();
        mapStream = null;
        Debug.LogWarning("[GillaContent] the map didn't open: " + why);
    }

    // ---- loading by name ----

    public static UnityEngine.Object Load(string name)
    {
        return Load<UnityEngine.Object>(name);
    }

    public static T Load<T>(string name) where T : UnityEngine.Object
    {
        if (string.IsNullOrEmpty(name)) return null;
        string path = InBundle(name, typeof(T));
        if (path != null)
        {
            T asset = contentBundle.LoadAsset<T>(path);
            if (asset != null) return asset;
        }
        return Resources.Load<T>(name);
    }

    public static Loading LoadAsync(string name)
    {
        return LoadAsync<UnityEngine.Object>(name);
    }

    public static Loading LoadAsync<T>(string name) where T : UnityEngine.Object
    {
        if (string.IsNullOrEmpty(name)) return new Loading(null);
        string path = InBundle(name, typeof(T));
        if (path != null) return new Loading(contentBundle.LoadAssetAsync<T>(path));
        return new Loading(Resources.LoadAsync<T>(name));
    }

    public static UnityEngine.Object[] LoadAll(string folder)
    {
        return LoadAll<UnityEngine.Object>(folder);
    }

    public static T[] LoadAll<T>(string folder) where T : UnityEngine.Object
    {
        if (contentBundle != null && named != null)
        {
            string prefix = Key(folder ?? "");
            if (prefix.Length > 0) prefix += "/";
            List<T> all = new List<T>();
            foreach (KeyValuePair<string, List<string>> kv in named)
            {
                if (!kv.Key.StartsWith(prefix, StringComparison.Ordinal)) continue;
                string path = Pick(kv.Value, typeof(T));
                if (path == null) continue;
                T asset = contentBundle.LoadAsset<T>(path);
                if (asset != null) all.Add(asset);
            }
            if (all.Count > 0) return all.ToArray();
        }
        return Resources.LoadAll<T>(folder ?? "");
    }

    private static string InBundle(string name, Type type)
    {
        if (contentBundle == null || named == null) return null;
        List<string> paths;
        if (!named.TryGetValue(Key(name), out paths)) return null;
        return Pick(paths, type);
    }

    // A name as Resources would take it: lower case, forward slashes, no extension, no folders above
    // the content root. (How the shipped bundle's paths were rooted isn't known; Resources-style names
    // and ".../resources/..." / ".../content/..." paths all come out the same.)
    public static string Key(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        string k = name.Replace('\\', '/').Trim().Trim('/').ToLowerInvariant();
        int root = k.LastIndexOf("/resources/", StringComparison.Ordinal);
        if (root >= 0) k = k.Substring(root + 11);
        else if (k.StartsWith("resources/", StringComparison.Ordinal)) k = k.Substring(10);
        else
        {
            root = k.IndexOf("/content/", StringComparison.Ordinal);
            if (root >= 0 && k.StartsWith("assets/", StringComparison.Ordinal)) k = k.Substring(root + 9);
        }
        int slash = k.LastIndexOf('/');
        int dot = k.LastIndexOf('.');
        if (dot > slash + 1) k = k.Substring(0, dot);
        return k;
    }

    public static Dictionary<string, List<string>> Index(string[] names)
    {
        Dictionary<string, List<string>> index = new Dictionary<string, List<string>>();
        if (names == null) return index;
        for (int i = 0; i < names.Length; i++)
        {
            string key = Key(names[i]);
            List<string> list;
            if (!index.TryGetValue(key, out list))
            {
                list = new List<string>(1);
                index[key] = list;
            }
            list.Add(names[i]);
        }
        return index;
    }

    // Whether an asset path can be of a type (by its extension).
    public static bool Fits(string name, Type type)
    {
        if (type == null || type == typeof(UnityEngine.Object)) return true;
        string ext = Path.GetExtension(name ?? "").ToLowerInvariant();
        if (typeof(GameObject).IsAssignableFrom(type) || typeof(Component).IsAssignableFrom(type)) return ext == ".prefab" || ext == ".fbx" || ext == ".obj";
        if (typeof(Material).IsAssignableFrom(type)) return ext == ".mat";
        if (typeof(Shader).IsAssignableFrom(type)) return ext == ".shader" || ext == ".shadergraph";
        if (typeof(Sprite).IsAssignableFrom(type) || typeof(Texture).IsAssignableFrom(type))
            return ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".tga" || ext == ".psd" || ext == ".exr" || ext == ".tif" || ext == ".asset" || ext == ".rendertexture";
        if (typeof(AudioClip).IsAssignableFrom(type)) return ext == ".wav" || ext == ".ogg" || ext == ".mp3" || ext == ".aif" || ext == ".aiff";
        if (typeof(AnimationClip).IsAssignableFrom(type)) return ext == ".anim" || ext == ".fbx";
        if (typeof(RuntimeAnimatorController).IsAssignableFrom(type)) return ext == ".controller" || ext == ".overridecontroller";
        if (typeof(Font).IsAssignableFrom(type)) return ext == ".ttf" || ext == ".otf" || ext == ".fontsettings";
        if (typeof(TextAsset).IsAssignableFrom(type)) return ext == ".txt" || ext == ".json" || ext == ".bytes" || ext == ".csv" || ext == ".xml";
        if (typeof(Mesh).IsAssignableFrom(type)) return ext == ".asset" || ext == ".fbx" || ext == ".obj" || ext == ".mesh";
        if (typeof(ScriptableObject).IsAssignableFrom(type)) return ext == ".asset";
        return true;
    }

    private static string Pick(List<string> names, Type type)
    {
        if (names == null) return null;
        for (int i = 0; i < names.Count; i++)
        {
            if (Fits(names[i], type)) return names[i];
        }
        return null;
    }

    // ---- the APK's zip directory ----

    // Whether an entry is packed in this player's APK (never, for a build of this project).
    private static bool Packed(string entry, out long at, out long size, out string why)
    {
        at = 0;
        size = 0;
        if (Application.platform != RuntimePlatform.Android)
        {
            why = "not an APK";
            return false;
        }
        return FindStored(Application.dataPath, entry, out at, out size, out why);
    }

    // Finds an uncompressed (stored) entry in a zip: where its bytes start and how many there are.
    internal static bool FindStored(string zipPath, string name, out long dataOffset, out long size, out string why)
    {
        dataOffset = 0;
        size = 0;
        why = null;
        if (string.IsNullOrEmpty(zipPath) || !File.Exists(zipPath))
        {
            why = "no file";
            return false;
        }
        byte[] want = Encoding.UTF8.GetBytes(name ?? "");
        try
        {
            using (FileStream f = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                long length = f.Length;
                int tail = (int)Math.Min(length, 22 + 65535);
                byte[] end = new byte[tail];
                f.Seek(length - tail, SeekOrigin.Begin);
                ReadAll(f, end, tail);
                int eocd = -1;
                for (int i = tail - 22; i >= 0; i--)
                {
                    if (U32(end, i) == 0x06054b50u)
                    {
                        eocd = i;
                        break;
                    }
                }
                if (eocd < 0)
                {
                    why = "not a zip";
                    return false;
                }
                int entries = U16(end, eocd + 10);
                uint dirSize = U32(end, eocd + 12);
                uint dirAt = U32(end, eocd + 16);
                if (dirAt == 0xFFFFFFFFu || dirSize == 0xFFFFFFFFu)
                {
                    why = "zip64 isn't handled";
                    return false;
                }
                byte[] dir = new byte[dirSize];
                f.Seek(dirAt, SeekOrigin.Begin);
                ReadAll(f, dir, (int)dirSize);
                int p = 0;
                for (int e = 0; e < entries && p + 46 <= dir.Length; e++)
                {
                    if (U32(dir, p) != 0x02014b50u)
                    {
                        why = "the zip directory is broken";
                        return false;
                    }
                    int method = U16(dir, p + 10);
                    uint packedSize = U32(dir, p + 20);
                    int nameLength = U16(dir, p + 28);
                    int extraLength = U16(dir, p + 30);
                    int commentLength = U16(dir, p + 32);
                    uint local = U32(dir, p + 42);
                    if (nameLength == want.Length && Same(dir, p + 46, want))
                    {
                        if (method != 0)
                        {
                            why = "it's compressed";
                            return false;
                        }
                        byte[] header = new byte[30];
                        f.Seek(local, SeekOrigin.Begin);
                        ReadAll(f, header, 30);
                        if (U32(header, 0) != 0x04034b50u)
                        {
                            why = "no local header";
                            return false;
                        }
                        dataOffset = local + 30L + U16(header, 26) + U16(header, 28);
                        size = packedSize;
                        return true;
                    }
                    p += 46 + nameLength + extraLength + commentLength;
                }
                why = "not in the zip";
                return false;
            }
        }
        catch (Exception ex)
        {
            why = ex.GetType().Name;
            return false;
        }
    }

    private static void ReadAll(Stream s, byte[] b, int n)
    {
        int got = 0;
        while (got < n)
        {
            int r = s.Read(b, got, n - got);
            if (r <= 0) throw new EndOfStreamException();
            got += r;
        }
    }

    private static uint U32(byte[] b, int i)
    {
        return (uint)(b[i] | (b[i + 1] << 8) | (b[i + 2] << 16) | (b[i + 3] << 24));
    }

    private static int U16(byte[] b, int i)
    {
        return b[i] | (b[i + 1] << 8);
    }

    private static bool Same(byte[] b, int at, byte[] w)
    {
        if (at + w.Length > b.Length) return false;
        for (int i = 0; i < w.Length; i++)
        {
            if (b[at + i] != w[i]) return false;
        }
        return true;
    }

    // ---- loading in the background ----

    public sealed class Loading : CustomYieldInstruction
    {
        private readonly AsyncOperation op;

        internal Loading(AsyncOperation op)
        {
            this.op = op;
        }

        public override bool keepWaiting { get { return op != null && !op.isDone; } }
        public bool isDone { get { return op == null || op.isDone; } }

        public UnityEngine.Object asset
        {
            get
            {
                ResourceRequest r = op as ResourceRequest;
                if (r != null) return r.asset;
                AssetBundleRequest b = op as AssetBundleRequest;
                if (b != null) return b.asset;
                return null;
            }
        }
    }

    // ---- a packed bundle, decrypted as it is read ----

    private sealed class MapStream : Stream
    {
        private FileStream file;
        private readonly long start;
        private readonly long length;
        private readonly byte[] key;
        private readonly byte[] nonce;
        private readonly object gate = new object();
        private long position;
        private long fileTicks;
        private long cipherTicks;
        private long bytes;
        private int reads;

        public MapStream(string path, long start, long length, byte[] key, byte[] nonce)
        {
            file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
            this.start = start;
            this.length = length;
            this.key = key;
            this.nonce = nonce;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            lock (gate)
            {
                if (file == null) throw new ObjectDisposedException("MapStream");
                if (position >= length || count <= 0) return 0;
                if (count > length - position) count = (int)(length - position);
                long t0 = Stopwatch.GetTimestamp();
                file.Seek(start + position, SeekOrigin.Begin);
                int n = file.Read(buffer, offset, count);
                long t1 = Stopwatch.GetTimestamp();
                if (n > 0) GillaChaCha.Xor(key, nonce, position, buffer, offset, n);
                long t2 = Stopwatch.GetTimestamp();
                fileTicks += t1 - t0;
                cipherTicks += t2 - t1;
                position += n;
                bytes += n;
                reads++;
                return n;
            }
        }

        public string Report()
        {
            double ms = 1000.0 / Stopwatch.Frequency;
            return (bytes / 1048576.0).ToString("0.0") + " MB in " + reads + " reads (file " + (fileTicks * ms).ToString("0") + " ms, cipher " + (cipherTicks * ms).ToString("0") + " ms)";
        }

        public override bool CanRead { get { return true; } }
        public override bool CanSeek { get { return true; } }
        public override bool CanWrite { get { return false; } }
        public override long Length { get { return length; } }

        public override long Position
        {
            get { return position; }
            set { Seek(value, SeekOrigin.Begin); }
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            lock (gate)
            {
                long to = origin == SeekOrigin.Begin ? offset : origin == SeekOrigin.Current ? position + offset : length + offset;
                if (to < 0) throw new IOException("seek before the start");
                position = to;
                return position;
            }
        }

        public override void Flush()
        {
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        protected override void Dispose(bool disposing)
        {
            lock (gate)
            {
                if (disposing && file != null) file.Dispose();
                file = null;
            }
            base.Dispose(disposing);
        }
    }
}

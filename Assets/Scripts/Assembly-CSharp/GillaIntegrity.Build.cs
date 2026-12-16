// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The rest of the shipped GillaIntegrity: its lists, the line parsers, and the probes.
//
// In the shipped game this checked, at start and then all the time (GillaIntegrityWatch): the APK's signer
// and installer, an OBB, a version file online (outdated builds were turned away), /proc/self/maps for
// injected or stray libraries (frida, gadgets, mod loaders), frida/debugger ports and threads, a tracer,
// root (su, Magisk mounts, root apps), cheat apps, hooked libc entry points and the game's own code pages
// (GillaCodeCheck), and refused rooms (RefuseLive) when it found something.
//
// Restored project (no integrity enforcement): the verdict is always Cleared (GillaIntegrity.cs). The pure
// helpers (parsing a maps/mounts/status line, the folder rules, the list hashes) are real; every probe of
// the device answers "nothing found" without looking, the version file is never fetched, and Fail /
// RefuseLive only write a log line. Nobody is turned away, kicked or blocked by anything here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

#pragma warning disable 0169, 0414, 0649
public partial class GillaIntegrity : MonoBehaviour
{
    // The shipped build fetched a version file here (latest build, minimum build, net version, signers).
    // Not fetched in this build: an "outdated" verdict would turn players away.
    public const string VersionUrl = "";

    private static string apkSigner;
    private static readonly List<string> outdated = new List<string>();
    private static readonly List<string> tampered = new List<string>();
    private static readonly List<string> watched = new List<string>();
    // What the code-page check and frida look found (never set here).
    public static string CodeChanged;
    public static string FridaFound;
    private static List<string> codeFolders;
    private static string codeApk;
    private static bool codeByPagemap;
    private static long codeNextAt;
    private static TypeFilter filterAtStart;
    private static TypeFilter filterIgnoreCaseAtStart;
    private static bool filtersNoted;
    // Executable mappings that weren't the game's own at start (never read here).
    public static List<GillaCodeCheck.ForeignPiece> ForeignAtStart;
    private static bool notFridaSaid;

    public static string LiveRefusal { get; private set; }
    public static string CheatAppFound { get; private set; }

    // Everything the checks noted (only ever by a direct call to Fail here; it changes no verdict).
    public static IReadOnlyList<string> Found
    {
        get
        {
            List<string> all = new List<string>(outdated);
            all.AddRange(tampered);
            all.AddRange(watched);
            return all;
        }
    }

    // ---- the lists ----

    private static readonly string[] storeInstallers = { "com.oculus.horizon", "com.oculus.store", "com.android.vending" };
    private static readonly string[] injected = { "frida", "gadget", "gum-js", "xposed", "lsposed", "substrate", "zygisk", "riru", "melonloader", "bepinex", "il2cppdumper", "gameguardian" };
    private static readonly string[] fridaThreads = { "gum-js-loop", "gmain", "gdbus", "pool-frida", "linjector" };
    private static readonly int[] fridaPorts = { 27042, 27043 };
    private static readonly int[] debuggerPorts = { 5039, 23946 };
    private static readonly int[] watchPorts = { 27042, 27043, 5039, 23946 };
    private static readonly string[] glibThreads = { "gmain", "gdbus" };
    private static readonly string[] rootPaths = { "/system/bin/su", "/system/xbin/su", "/sbin/su", "/data/adb/magisk", "/data/adb/ksu" };
    private static readonly string[] rootApps = { "com.topjohnwu.magisk", "me.weishu.kernelsu" };
    // package=name
    private static readonly string[] cheatApps = { "com.cih.game_cih=GameCIH", "catch_.me_.if_.you_.can_=GameGuardian", "com.chelpus.lackypatch=Lucky Patcher", "org.sbtools.gamehack=SB Game Hacker" };
    private static readonly string[] fridaFiles = { "/data/local/tmp/frida-server", "/data/local/tmp/re.frida.server" };
    // The game's own native libraries (the shipped APK's lib/arm64-v8a).
    private static readonly string[] nativeLibs =
    {
        "libUnityOpenXR.so", "lib_burst_generated.so", "libc++_shared.so", "libgame.so", "libil2cpp.so", "liblck_core.so",
        "liblck_rs.so", "liblck_streaming_rs.so", "libmain.so", "libminirtmp.so", "libnanosockets.so", "libnative_microphone.so",
        "libngfx_rs.so", "libopenxr_loader.so", "libopus_egpv.so", "libovrplatformloader.so", "libunity.so", "libwebrtc-audio.so"
    };
    private static readonly string[] libcHookSpots = { "open", "openat", "read", "pread64", "mmap", "mprotect", "dlopen", "dlsym", "ptrace" };
    private static readonly string[] injectDirs = { "/data/local/tmp/", "/sdcard/", "/storage/emulated/", "/mnt/sdcard/" };
    private static readonly string[] trustedLibRoots = { "/system/", "/apex/", "/vendor/", "/product/", "/system_ext/", "/odm/" };

    private static string[] StoreInstallers { get { return storeInstallers; } }
    private static string[] Injected { get { return injected; } }
    private static string[] FridaThreads { get { return fridaThreads; } }
    private static int[] FridaPorts { get { return fridaPorts; } }
    private static int[] DebuggerPorts { get { return debuggerPorts; } }
    private static int[] WatchPorts { get { return watchPorts; } }
    private static string[] GlibThreads { get { return glibThreads; } }
    private static string[] RootPaths { get { return rootPaths; } }
    public static string[] RootApps { get { return rootApps; } }
    public static string[] CheatApps { get { return cheatApps; } }
    private static string[] FridaFiles { get { return fridaFiles; } }
    public static string[] NativeLibs { get { return nativeLibs; } }
    private static string[] LibcHookSpots { get { return libcHookSpots; } }
    private static string[] InjectDirs { get { return injectDirs; } }
    private static string[] TrustedLibRoots { get { return trustedLibRoots; } }

    // A hash of every list (FNV-1a, 64 bit): the shipped build compared it with one baked in, to tell
    // when someone had patched the lists in memory.
    public static ulong HashLists()
    {
        ulong h = 14695981039346656037UL;
        h = Mix(h, storeInstallers);
        h = Mix(h, injected);
        h = Mix(h, fridaThreads);
        h = Mix(h, fridaPorts);
        h = Mix(h, debuggerPorts);
        h = Mix(h, watchPorts);
        h = Mix(h, glibThreads);
        h = Mix(h, rootPaths);
        h = Mix(h, rootApps);
        h = Mix(h, cheatApps);
        h = Mix(h, fridaFiles);
        h = Mix(h, nativeLibs);
        h = Mix(h, libcHookSpots);
        h = Mix(h, injectDirs);
        h = Mix(h, trustedLibRoots);
        return h;
    }

    private static ulong Step(ulong h, uint v)
    {
        for (int i = 0; i < 4; i++)
        {
            h ^= (v >> (i * 8)) & 0xFF;
            h *= 1099511628211UL;
        }
        return h;
    }

    private static ulong Mix(ulong h, string[] list)
    {
        if (list == null) return Step(h, 0xFFFFFFFFu);
        h = Step(h, (uint)list.Length);
        for (int i = 0; i < list.Length; i++) h = Mix(h, Encoding.UTF8.GetBytes(list[i] ?? ""));
        return h;
    }

    private static ulong Mix(ulong h, int[] list)
    {
        if (list == null) return Step(h, 0xFFFFFFFFu);
        h = Step(h, (uint)list.Length);
        for (int i = 0; i < list.Length; i++) h = Step(h, (uint)list[i]);
        return h;
    }

    private static ulong Mix(ulong h, byte[] bytes)
    {
        h = Step(h, (uint)bytes.Length);
        for (int i = 0; i < bytes.Length; i++)
        {
            h ^= bytes[i];
            h *= 1099511628211UL;
        }
        return h;
    }

    // There is no baked hash in this build to compare with.
    public static string ListsChanged()
    {
        return null;
    }

    public static string ListsChangedFrom(ulong sum)
    {
        ulong now = HashLists();
        return now == sum ? null : "the check lists changed (" + now.ToString("x16", CultureInfo.InvariantCulture) + ")";
    }

    // A cheat app's name from its package (null when it isn't one of the list).
    public static string CheatAppName(string package)
    {
        if (string.IsNullOrEmpty(package)) return null;
        for (int i = 0; i < cheatApps.Length; i++)
        {
            int eq = cheatApps[i].IndexOf('=');
            if (eq > 0 && string.Equals(cheatApps[i].Substring(0, eq), package, StringComparison.Ordinal)) return cheatApps[i].Substring(eq + 1);
        }
        return null;
    }

    // ---- what counts as the game's own code ----

    public static bool OwnCodeIn(string path, List<string> folders, string apk)
    {
        return OwnCodeIn(path, folders, apk, nativeLibs);
    }

    public static bool OwnCodeIn(string path, List<string> folders, string apk, string[] libs)
    {
        if (string.IsNullOrEmpty(path)) return false;
        if (!string.IsNullOrEmpty(apk) && string.Equals(path, apk, StringComparison.Ordinal)) return true;
        if (!InOwnFolders(path, folders)) return false;
        return OurLib(Path.GetFileName(path), libs);
    }

    // The folders the game's own libraries are mapped from (split APKs put them in their own folders).
    public static List<string> WithOwnLibFolders(List<string> folders, List<GillaCodeCheck.Mapping> maps)
    {
        List<string> all = folders != null ? new List<string>(folders) : new List<string>();
        if (maps == null) return all;
        for (int i = 0; i < maps.Count; i++)
        {
            string path = maps[i].path;
            if (string.IsNullOrEmpty(path) || !OurLib(Path.GetFileName(path))) continue;
            string dir = path.Substring(0, path.LastIndexOf('/') + 1);
            if (dir.Length > 1 && !all.Contains(dir)) all.Add(dir);
        }
        return all;
    }

    // Changed code pages of the game's own libraries (GillaCodeCheck). Not looked at in this build.
    public static string CodeHooks(List<GillaCodeCheck.Mapping> maps, List<string> told, bool log)
    {
        return null;
    }

    public static bool CodeCheckDue()
    {
        return false;
    }

    private static void CodeCheckRan(string how)
    {
        codeByPagemap = how == "pagemap";
        codeNextAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 10L * 60L * 1000L;
    }

    private static Stamp LoadStamp()
    {
        TextAsset asset = Resources.Load<TextAsset>("GillaBuildStamp");
        if (asset == null) return null;
        try { return JsonUtility.FromJson<Stamp>(asset.text); }
        catch (Exception) { return null; }
    }

    // (The shipped build ran its checks here on an object Begin made; nothing makes one in this build.)
    private IEnumerator Start()
    {
        Begin();
        yield break;
    }

    // The shipped build told the game's owner what it found. Only a log line here.
    private static void TellOwner(List<string> found, bool turnedAway)
    {
        if (found == null || found.Count == 0) return;
        Debug.Log("[GillaIntegrity] noted (not acted on): " + string.Join(", ", found.ToArray()));
    }

    // ---- line parsers (pure) ----

    public static string InjectedIn(string mapsLine)
    {
        return InjectedIn(mapsLine, injected);
    }

    public static string InjectedIn(string mapsLine, string[] names)
    {
        if (string.IsNullOrEmpty(mapsLine) || names == null) return null;
        string path = PathOf(mapsLine);
        if (path.Length == 0) return null;
        string low = path.ToLowerInvariant();
        for (int i = 0; i < names.Length; i++)
        {
            if (!string.IsNullOrEmpty(names[i]) && low.Contains(names[i])) return names[i] + " (" + path + ")";
        }
        return null;
    }

    public static bool OurLib(string fileName)
    {
        return OurLib(fileName, nativeLibs);
    }

    public static bool OurLib(string fileName, string[] libs)
    {
        if (string.IsNullOrEmpty(fileName) || libs == null) return false;
        return Array.IndexOf(libs, fileName) >= 0;
    }

    public static List<string> OwnFolders(string libDir, string apk, string dataDir, string package)
    {
        List<string> list = new List<string>();
        _OwnFolders_g__Add_110_0(libDir, list);
        if (!string.IsNullOrEmpty(apk)) _OwnFolders_g__Add_110_0(Path.GetDirectoryName(apk), list);
        _OwnFolders_g__Add_110_0(dataDir, list);
        if (!string.IsNullOrEmpty(package))
        {
            _OwnFolders_g__Add_110_0("/data/data/" + package, list);
            _OwnFolders_g__Add_110_0("/data/user/0/" + package, list);
        }
        return list;
    }

    internal static void _OwnFolders_g__Add_110_0(string dir, List<string> list)
    {
        if (string.IsNullOrEmpty(dir)) return;
        dir = dir.Replace('\\', '/');
        if (!dir.EndsWith("/", StringComparison.Ordinal)) dir += "/";
        if (!list.Contains(dir)) list.Add(dir);
    }

    // A library from outside the game's folders (and not the system's).
    public static string StrayLibIn(string mapsLine, List<string> ownFolders)
    {
        string so = SoPathIn(mapsLine);
        if (so == null) return null;
        if (InOwnFolders(so, ownFolders)) return null;
        for (int i = 0; i < trustedLibRoots.Length; i++)
        {
            if (so.StartsWith(trustedLibRoots[i], StringComparison.Ordinal)) return null;
        }
        if (so.StartsWith("/data/", StringComparison.Ordinal)) return so;
        return null;
    }

    private static string SoPathIn(string mapsLine)
    {
        string path = PathOf(mapsLine);
        if (path.Length == 0 || path[0] != '/') return null;
        string file = Path.GetFileName(path);
        if (file.EndsWith(".so", StringComparison.Ordinal) || file.Contains(".so.")) return path;
        return null;
    }

    public static string InjectPathIn(string mapsLine)
    {
        return InjectPathIn(mapsLine, injectDirs);
    }

    public static string InjectPathIn(string mapsLine, string[] dirs)
    {
        string path = PathOf(mapsLine);
        if (path.Length == 0 || dirs == null) return null;
        for (int i = 0; i < dirs.Length; i++)
        {
            if (!string.IsNullOrEmpty(dirs[i]) && path.StartsWith(dirs[i], StringComparison.Ordinal)) return path;
        }
        return null;
    }

    public static string StrayLibAnywhereIn(string mapsLine, string[] trustedRoots, List<string> ownFolders)
    {
        string so = SoPathIn(mapsLine);
        if (so == null || InOwnFolders(so, ownFolders)) return null;
        if (trustedRoots != null)
        {
            for (int i = 0; i < trustedRoots.Length; i++)
            {
                if (!string.IsNullOrEmpty(trustedRoots[i]) && so.StartsWith(trustedRoots[i], StringComparison.Ordinal)) return null;
            }
        }
        return so;
    }

    public static string GlibThreadIn(string threadName)
    {
        string t = (threadName ?? "").Trim();
        return Array.IndexOf(glibThreads, t) >= 0 ? t : null;
    }

    // A /proc/self/status text: who traces this process (TracerPid not 0).
    public static string TracerIn(string status)
    {
        if (string.IsNullOrEmpty(status)) return null;
        string[] lines = status.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (!line.StartsWith("TracerPid:", StringComparison.Ordinal)) continue;
            string pid = line.Substring(10).Trim();
            return pid.Length == 0 || pid == "0" ? null : "traced by " + pid;
        }
        return null;
    }

    public static string MagiskMountIn(string mountsLine)
    {
        if (string.IsNullOrEmpty(mountsLine)) return null;
        string low = mountsLine.ToLowerInvariant();
        return low.Contains("magisk") || low.Contains("/data/adb/") ? mountsLine.Trim() : null;
    }

    // What ro.debuggable / ro.secure / ro.build.tags say about the firmware.
    public static List<string> FirmwareSays(string debuggable, string secure, string tags)
    {
        List<string> said = new List<string>();
        if ((debuggable ?? "").Trim() == "1") said.Add("debuggable firmware");
        if ((secure ?? "").Trim() == "0") said.Add("insecure firmware");
        if ((tags ?? "").Contains("test-keys")) said.Add("test-keys firmware");
        return said;
    }

    // ---- probes (none of them look at anything in this build) ----

    public static bool PortOpen(int port)
    {
        return false;
    }

    private static int OpenOf(int[] ports)
    {
        if (ports == null) return -1;
        for (int i = 0; i < ports.Length; i++)
        {
            if (PortOpen(ports[i])) return ports[i];
        }
        return -1;
    }

    public static string DebuggerServer()
    {
        return null;
    }

    public static string AdbOverWifi()
    {
        return null;
    }

    public static string GlibThread()
    {
        return null;
    }

    public static string Tracer()
    {
        return null;
    }

    public static string RootPath()
    {
        return null;
    }

    // What GillaIntegrityWatch looked for over and over. Nothing, here.
    public static string LiveFinding()
    {
        return null;
    }

    public static string FridaThreadIn(string threadName)
    {
        string t = (threadName ?? "").Trim();
        if (t.Length == 0) return null;
        for (int i = 0; i < fridaThreads.Length; i++)
        {
            if (t.StartsWith(fridaThreads[i], StringComparison.Ordinal)) return t;
        }
        return null;
    }

    public static string FridaThread()
    {
        return null;
    }

    public static string FridaServer()
    {
        return null;
    }

    // Notes the reflection type filters at start (the shipped build looked for them being swapped).
    private static void NoteStart()
    {
        try { NoteFilters(false); }
        catch (Exception) { }   // only ever a note: never let it stop start-up
    }

    private static void NoteFilters(bool again)
    {
        TypeFilter name = Module.FilterTypeName;
        TypeFilter ignoreCase = Module.FilterTypeNameIgnoreCase;
        if (!again || !filtersNoted)
        {
            filterAtStart = name;
            filterIgnoreCaseAtStart = ignoreCase;
            filtersNoted = true;
            return;
        }
        if (!ReferenceEquals(name, filterAtStart) || !ReferenceEquals(ignoreCase, filterIgnoreCaseAtStart))
        {
            Debug.Log("[GillaIntegrity] the reflection type filters changed since start (noted only)");
        }
    }

    public static string BridgeRan()
    {
        return null;
    }

    public static string BridgeFinding()
    {
        return null;
    }

    public static bool InOwnFolders(string path, List<string> folders)
    {
        if (string.IsNullOrEmpty(path) || folders == null) return false;
        for (int i = 0; i < folders.Count; i++)
        {
            if (!string.IsNullOrEmpty(folders[i]) && path.StartsWith(folders[i], StringComparison.Ordinal)) return true;
        }
        return false;
    }

    public static string ForeignFinding()
    {
        return null;
    }

    public static string LibcHooked(List<GillaCodeCheck.Mapping> maps, bool log)
    {
        return null;
    }

    private static string Frida(string what)
    {
        if (!notFridaSaid)
        {
            notFridaSaid = true;
            Debug.Log("[GillaIntegrity] frida checks are off in this build");
        }
        return string.IsNullOrEmpty(what) ? null : "frida: " + what;
    }

    // Notes a finding. The shipped build set the verdict (Outdated/Tampered) and turned the build away;
    // here the verdict stays Cleared.
    private static void Fail(List<string> list, char code, string why)
    {
        if (list != null) list.Add(code + ": " + why);
        Debug.Log("[GillaIntegrity] noted " + code + " (" + why + "), not acted on in this build");
    }

    // The shipped build refused rooms from here on. Only a log line in this build: nobody is refused.
    public static void RefuseLive(char code, string why)
    {
        watched.Add(code + ": " + why);
        Debug.Log("[GillaIntegrity] would refuse rooms (" + code + ": " + why + "); off in this build");
    }

    // The version file isn't fetched (VersionUrl is empty).
    private IEnumerator CheckVersion()
    {
        if (string.IsNullOrEmpty(VersionUrl)) yield break;
    }

    private static string ObbOpen()
    {
        return null;
    }

    private static bool IsObb(string path)
    {
        return !string.IsNullOrEmpty(path) && path.EndsWith(".obb", StringComparison.OrdinalIgnoreCase);
    }

    // The shipped build read the APK's signer and installer here. Only the stamp's signer is noted.
    private void CheckApk()
    {
        apkSigner = Build != null ? Build.signer : null;
    }

    private static bool Installed(AndroidJavaObject pm, string package)
    {
        return false;
    }

    private static string Shell(string command)
    {
        return null;
    }

    // The path field of a /proc/self/maps line ("" when it has none).
    private static string PathOf(string mapsLine)
    {
        if (string.IsNullOrEmpty(mapsLine)) return "";
        GillaCodeCheck.Mapping m;
        if (GillaCodeCheck.ParseMapsLine(mapsLine, out m)) return m.path ?? "";
        int slash = mapsLine.IndexOf('/');
        return slash < 0 ? "" : mapsLine.Substring(slash).Trim();
    }
}
#pragma warning restore 0169, 0414, 0649

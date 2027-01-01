// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (ISIL), not the original source.
// Puts the LIV camera's videos and photos into the headset's gallery, in the game's album, one at a time
// on its own thread:
//  - Save: a file into the album (Movies/<album> or Pictures/<album>) through the game's Java side
//    (com.gilla.gallery.GillaGallery.save, MediaStore). Three tries, 2 s and 8 s apart; the file is
//    removed once it's in. The same file asked twice is saved once (both are told).
//  - At start: what an earlier run left half-saved (LIV's temporary files with the game's prefix, and
//    NGallery's folder) is put into the gallery 20 s in; a video cut off before its index is deleted.
// The build's patched LIV hands every save here (FileUtility.CopyToGalleryOverride = Save) and keeps
// its own way as FileUtility.CopyToGalleryLiv; Save gives a file it can't place back to LIV.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Liv.Lck.Settings;
using Liv.Lck.Utilities;
using UnityEngine;

public static class GillaGallery
{
    private sealed class Job
    {
        public readonly TaskCompletionSource<bool> task = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly List<Action<bool, string>> told = new List<Action<bool, string>>();
        public bool finished;
        public bool ok;
        public string where;
    }

    // Tests: where PutInFolder puts things.
    public static string RootForTest;
    // How long (ms) before the 2nd and the 3rd try.
    private static readonly int[] TryAgainAfter = new int[] { 2000, 8000 };
    private static readonly Queue<Action> queue = new Queue<Action>();
    private static bool working;
    private static int saved;
    private static int failed;
    private static int rescued;
    private static int dropped;
    private static int busy;
    private static int handedOff;
    private static string lastWhere;
    private static string lastTrouble;
    private static string root;
    private static Timer rescueLater;
    private static AndroidJavaClass java;
    private static readonly Dictionary<string, Job> jobs = new Dictionary<string, Job>(StringComparer.Ordinal);

    public static string LastWhere => lastWhere;
    public static string LastTrouble => lastTrouble;
    public static int Saved => Volatile.Read(ref saved);
    public static int Failed => Volatile.Read(ref failed);
    public static int Rescued => Volatile.Read(ref rescued);
    public static int Dropped => Volatile.Read(ref dropped);
    public static int Busy => Volatile.Read(ref busy);
    // How many files have been given to Save so far.
    public static int HandedOff => Volatile.Read(ref handedOff);

    // RECOVERY: kept for project callers (not in build) -- GillaLivCamera stages its own photos here; the
    // build's half-saved folder (NGallery's), which Begin looks through for leftovers.
    public static string Halfway => Path.Combine(Application.persistentDataPath, "NGallery");

    // RECOVERY: kept for project callers (not in build) -- LIV's album and file prefix, as Begin reads them.
    public static string Album
    {
        get
        {
            try
            {
                string a = LckSettings.Instance.RecordingAlbumName;
                if (!string.IsNullOrEmpty(a)) return a;
            }
            catch (Exception) { }
            return "Gilla";
        }
    }

    // RECOVERY: kept for project callers (not in build).
    public static string Prefix
    {
        get
        {
            try
            {
                string p = LckSettings.Instance.RecordingFilenamePrefix;
                if (!string.IsNullOrEmpty(p)) return p;
            }
            catch (Exception) { }
            return "Gilla";
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Begin()
    {
        // The Java side, told the activity.
        try
        {
            java = new AndroidJavaClass("com.gilla.gallery.GillaGallery");
            using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                java.CallStatic("init", new object[] { activity });
            }
        }
        catch (Exception)
        {
            // RECOVERY: unsure — the build's handler isn't readable; no Java side means none here.
        }
        HandOff();
        string album = LckSettings.Instance.RecordingAlbumName;
        string halfway = Path.Combine(Application.persistentDataPath, "NGallery");
        List<List<string>> left = FindLeftovers(Application.temporaryCachePath, halfway, LckSettings.Instance.RecordingFilenamePrefix);
        if (left.Count > 0)
        {
            Debug.Log("[GillaGallery] " + left.Count + " photo(s) and video(s) left from before (a save cut off, or NGallery's): into the gallery in " + 20 + " s");
            Action rescue = null;
            rescueLater = new Timer(_ =>
            {
                if (rescue == null)
                {
                    rescue = () => Rescue(left, album, halfway);
                }
                Enqueue(rescue);
            }, null, 20000, Timeout.Infinite);
        }
        else
        {
            RemoveIfEmpty(halfway);
        }
    }

    // The build sets FileUtility.CopyToGalleryOverride = Save. RECOVERY: the project's stock LIV has no
    // such hook (nor CopyToGalleryLiv), so it's set by name where there is one; with stock LIV, LIV saves
    // its own recordings itself.
    private static MethodInfo livsCopy;

    private static void HandOff()
    {
        const BindingFlags any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        try
        {
            Type fu = typeof(FileUtility);
            livsCopy = fu.GetMethod("CopyToGalleryLiv", any, null, new Type[] { typeof(string), typeof(string), typeof(Action<bool, string>) }, null);
            FieldInfo hook = fu.GetField("CopyToGalleryOverride", any);
            if (hook != null && hook.FieldType == typeof(Func<string, string, Action<bool, string>, Task>) && livsCopy != null)
            {
                Func<string, string, Action<bool, string>, Task> mine = Save;
                hook.SetValue(null, mine);
            }
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }
    }

    // Into the album. done(ok, where-or-why) is told on the gallery's thread; the task says ok too.
    public static Task<bool> Save(string file, string album, Action<bool, string> done)
    {
        // Not a video or a photo: LIV's own way.
        if (KindOf(file).Item1 == null)
        {
            return LivsOwnWay(file, album, done);
        }
        // RECOVERY: the project has no com.gilla.gallery Java side (the build's plugin), so without it
        // the file goes LIV's own way (NativeGallery) rather than failing.
        if (java == null)
        {
            return LivsOwnWay(file, album, done);
        }
        string key = KeyOf(file);
        Job job;
        bool already = false;
        string was = null;
        lock (jobs)
        {
            if (jobs.TryGetValue(key, out job))
            {
                if (!job.finished)
                {
                    if (done != null)
                    {
                        job.told.Add(done);
                    }
                    return job.task.Task;
                }
                if (job.ok && !File.Exists(file))
                {
                    already = true;
                    was = job.where;
                }
            }
            if (!already)
            {
                job = new Job();
                if (done != null)
                {
                    job.told.Add(done);
                }
                jobs[key] = job;
            }
        }
        if (already)
        {
            // Saved before: told so straight away.
            if (done != null)
            {
                done(true, was);
            }
            return Task.FromResult(true);
        }
        Interlocked.Increment(ref busy);
        Interlocked.Increment(ref handedOff);
        Job mine = job;
        Enqueue(() =>
        {
            bool ok = false;
            string where = null;
            try
            {
                ok = SaveNow(file, album, out where);
            }
            finally
            {
                Action<bool, string>[] tell;
                lock (jobs)
                {
                    mine.finished = true;
                    mine.ok = ok;
                    mine.where = where;
                    tell = mine.told.ToArray();
                    mine.told.Clear();
                }
                Interlocked.Decrement(ref busy);
                for (int i = 0; i < tell.Length; i++)
                {
                    try
                    {
                        tell[i](ok, where);
                    }
                    catch (Exception e)
                    {
                        Debug.LogException(e);
                    }
                }
                mine.task.TrySetResult(ok);
            }
        });
        return job.task.Task;
    }

    private static string KeyOf(string file)
    {
        try
        {
            return Path.GetFullPath(file);
        }
        catch (Exception)
        {
            return file;
        }
    }

    // Waits (up to ms) for a file to be given to Save after `before` were.
    public static bool WaitForHandOff(int before, int ms)
    {
        DateTime until = DateTime.UtcNow.AddMilliseconds(ms);
        while (HandedOff <= before && !(DateTime.UtcNow >= until))
        {
            Thread.Sleep(20);
        }
        return HandedOff > before;
    }

    // LIV's own way into the gallery (the build's patched FileUtility.CopyToGalleryLiv).
    private static async Task<bool> LivsOwnWay(string file, string album, Action<bool, string> done)
    {
        Task copying;
        // RECOVERY: stock LIV has no CopyToGalleryLiv; its CopyToGallery is that same way.
        if (livsCopy != null)
        {
            copying = livsCopy.Invoke(null, new object[] { file, album, done }) as Task;
        }
        else
        {
            copying = FileUtility.CopyToGallery(file, album, done);
        }
        if (copying != null)
        {
            await copying;
        }
        return true;
    }

    // Up to three tries (the 2nd and 3rd after TryAgainAfter, while the file is still there).
    private static bool SaveNow(string file, string album, out string where)
    {
        where = null;
        string why = null;
        for (int attempt = 0; attempt != 3; attempt++)
        {
            if (where != null)
            {
                break;
            }
            if (attempt != 0)
            {
                if (!File.Exists(file))
                {
                    break;
                }
                Thread.Sleep(TryAgainAfter[attempt - 1]);
            }
            try
            {
                where = Put(file, album, out why);
            }
            catch (Exception e)
            {
                why = e.GetType().Name + ": " + e.Message;
            }
        }
        if (where != null)
        {
            Delete(file);
            lastWhere = where;
            Interlocked.Increment(ref saved);
            Debug.Log("[GillaGallery] saved into the gallery: " + where);
        }
        else
        {
            lastTrouble = why;
            Interlocked.Increment(ref failed);
            Debug.LogWarning("[GillaGallery] couldn't save " + file + " into the gallery (" + why + ")" + (File.Exists(file) ? ": it's kept, and the next start tries again" : ""));
        }
        return where != null;
    }

    // (the gallery's folder, MIME type), or (null, null) for neither a video nor a photo.
    private static (string, string) KindOf(string file)
    {
        if (file == null)
        {
            return default;
        }
        string ext = Path.GetExtension(file).ToLowerInvariant();
        if (ext == ".mp4")
        {
            return ("Movies", "video/mp4");
        }
        if (ext == ".png")
        {
            return ("Pictures", "image/png");
        }
        if (ext == ".jpg" || ext == ".jpeg")
        {
            return ("Pictures", "image/jpeg");
        }
        return default;
    }

    // Through the Java side into MediaStore: where it went, or null (why says why).
    private static string Put(string file, string album, out string why)
    {
        why = null;
        (string, string) kind = KindOf(file);
        if (kind.Item1 == null)
        {
            why = "it's neither a video nor a photo";
            return null;
        }
        if (!File.Exists(file))
        {
            why = "it's not there: " + file;
            return null;
        }
        string folder = kind.Item1 + "/" + album + "/";
        string name = Path.GetFileName(file);
        if (java == null)
        {
            why = "no Java side";
            return null;
        }
        string said = java.CallStatic<string>("save", new object[] { file, folder, name, kind.Item2 });
        if (!string.IsNullOrEmpty(said) && said[0] != '!')
        {
            return said;
        }
        why = string.IsNullOrEmpty(said) ? "Android said nothing" : said.Substring(1);
        return null;
    }

    // A copy into a folder (under RootForTest): never over a longer file, checked for its length.
    // (Nothing in the build calls it.)
    private static string PutInFolder(string file, string dir, string name, out string why)
    {
        why = null;
        string top = RootForTest ?? (root ?? "GillaGallery");
        string folder = Path.Combine(top, dir.TrimEnd('/').Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(folder);
        long length = new FileInfo(file).Length;
        string path = Path.Combine(folder, name);
        if (File.Exists(path))
        {
            long there = new FileInfo(path).Length;
            if (there == length)
            {
                return path;
            }
            if (there < length)
            {
                File.Delete(path);
            }
            else
            {
                path = FreeName(folder, name);
            }
        }
        string part = path + ".part";
        File.Copy(file, part, true);
        long copied = new FileInfo(part).Length;
        if (copied == length)
        {
            File.Move(part, path);
            return path;
        }
        File.Delete(part);
        why = "copied " + copied + " of its " + length + " bytes";
        return null;
    }

    // name (1), name (2)... whichever isn't there yet.
    private static string FreeName(string folder, string name)
    {
        string stem = Path.GetFileNameWithoutExtension(name);
        string ext = Path.GetExtension(name);
        int n = 1;
        string path = Path.Combine(folder, stem + " (" + n + ")" + ext);
        while (File.Exists(path))
        {
            n++;
            path = Path.Combine(folder, stem + " (" + n + ")" + ext);
        }
        return path;
    }

    private static void Delete(string file)
    {
        try
        {
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaGallery] couldn't delete " + file + ": " + e.Message);
        }
    }

    private static void RemoveIfEmpty(string dir)
    {
        // RECOVERY: unsure — whether the build guards this with a try isn't readable.
        try
        {
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir) && Directory.GetFileSystemEntries(dir).Length == 0)
            {
                Directory.Delete(dir);
            }
        }
        catch (Exception) { }
    }

    // One job after another on the gallery's own thread.
    private static void Enqueue(Action work)
    {
        lock (queue)
        {
            queue.Enqueue(work);
            if (working)
            {
                return;
            }
            working = true;
        }
        Thread thread = new Thread(Work);
        thread.IsBackground = true;
        thread.Name = "GillaGallery";
        thread.Start();
    }

    private static void Work()
    {
        AndroidJNI.AttachCurrentThread();
        try
        {
            while (true)
            {
                Action next;
                lock (queue)
                {
                    if (queue.Count == 0)
                    {
                        working = false;
                        return;
                    }
                    next = queue.Dequeue();
                }
                try
                {
                    next();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }
        finally
        {
            AndroidJNI.DetachCurrentThread();
        }
    }

    // What earlier runs left: LIV's temporary files with the game's prefix (not Echo's), and anything in
    // the half-saved folder; the copies of one name together (biggest first), by name.
    public static List<List<string>> FindLeftovers(string temporary, string halfway, string prefix)
    {
        Dictionary<string, List<string>> byName = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        void Look(string dir, bool livsTemporary)
        {
            // RECOVERY: unsure — whether the build guards this with a try isn't readable.
            try
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                {
                    return;
                }
                string[] files = Directory.GetFiles(dir);
                for (int i = 0; i < files.Length; i++)
                {
                    string f = files[i];
                    string name = Path.GetFileName(f);
                    if (KindOf(name).Item1 == null)
                    {
                        continue;
                    }
                    if (livsTemporary && (!name.StartsWith(prefix + "_", StringComparison.Ordinal) || name.Contains("_Echo_")))
                    {
                        continue;
                    }
                    if (!byName.TryGetValue(name, out List<string> copies))
                    {
                        copies = new List<string>();
                        byName[name] = copies;
                    }
                    copies.Add(f);
                }
            }
            catch (Exception) { }
        }
        Look(temporary, true);
        Look(halfway, false);
        List<List<string>> found = new List<List<string>>();
        foreach (List<string> copies in byName.Values)
        {
            copies.Sort((a, b) => SizeOf(b).CompareTo(SizeOf(a)));
            found.Add(copies);
        }
        found.Sort((a, b) => string.CompareOrdinal(Path.GetFileName(a[0]), Path.GetFileName(b[0])));
        return found;
    }

    private static long SizeOf(string f)
    {
        try
        {
            return new FileInfo(f).Length;
        }
        catch (Exception)
        {
            // RECOVERY: unsure — the build's value for a file it can't read isn't readable.
            return 0;
        }
    }

    // Each leftover (its biggest copy still there) into the gallery; a video with no index is deleted.
    // (put in, deleted, kept for the next start)
    public static (int, int, int) Rescue(List<List<string>> leftovers, string album, string halfway)
    {
        int inNow = 0;
        int cut = 0;
        int kept = 0;
        if (leftovers != null)
        {
            foreach (List<string> copies in leftovers)
            {
                string f = copies.Find(File.Exists);
                if (f == null)
                {
                    continue;
                }
                string name = Path.GetFileName(f);
                if (KindOf(f).Item1 == "Movies" && !HasIndex(f))
                {
                    foreach (string c in copies)
                    {
                        Delete(c);
                    }
                    cut++;
                    Interlocked.Increment(ref dropped);
                    Debug.LogWarning("[GillaGallery] " + name + " from before was cut off (it has no index, so no player can open it): deleted, as LIV's own tidying did");
                    continue;
                }
                string why = null;
                string where;
                try
                {
                    where = Put(f, album, out why);
                }
                catch (Exception e)
                {
                    where = null;
                    why = e.GetType().Name + ": " + e.Message;
                }
                if (where != null)
                {
                    foreach (string c in copies)
                    {
                        Delete(c);
                    }
                    inNow++;
                    Interlocked.Increment(ref rescued);
                    lastWhere = where;
                    Debug.Log("[GillaGallery] " + name + " from before is in the gallery now: " + where);
                }
                else
                {
                    kept++;
                    Debug.LogWarning("[GillaGallery] " + name + " from before couldn't go into the gallery (" + why + "): the next start tries again");
                }
            }
        }
        RemoveIfEmpty(halfway);
        return (inNow, cut, kept);
    }

    // An MP4 plays only with its index (the 'moov' box): a walk of its top-level boxes.
    public static bool HasIndex(string path)
    {
        // RECOVERY: unsure — whether the build guards this with a try isn't readable.
        try
        {
            using (FileStream s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long length = s.Length;
                byte[] head = new byte[16];
                long at = 0;
                int boxes = 0;
                while (at + 8 <= length)
                {
                    s.Position = at;
                    if (!ReadAll(s, head, 0, 8))
                    {
                        return false;
                    }
                    long size = (uint)(head[0] << 24 | head[1] << 16 | head[2] << 8 | head[3]);
                    int header = 8;
                    if (size == 1)
                    {
                        if (!ReadAll(s, head, 8, 8))
                        {
                            return false;
                        }
                        size = 0;
                        for (int i = 8; i < 16; i++)
                        {
                            size = size << 8 | head[i];
                        }
                        header = 16;
                    }
                    else if (size == 0)
                    {
                        size = length - at;
                    }
                    if (size < header)
                    {
                        return false;
                    }
                    if (head[4] == 'm' && head[5] == 'o' && head[6] == 'o' && head[7] == 'v')
                    {
                        return true;
                    }
                    if (boxes > 99998)
                    {
                        return false;
                    }
                    at += size;
                    boxes++;
                }
            }
        }
        catch (Exception) { }
        return false;
    }

    private static bool ReadAll(Stream s, byte[] into, int at, int count)
    {
        while (count > 0)
        {
            int got = s.Read(into, at, count);
            if (got <= 0)
            {
                return false;
            }
            at += got;
            count -= got;
        }
        return true;
    }
}

// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// Puts the LIV camera's pictures and videos where the headset's gallery (or the PC's Videos and
// Pictures folders) shows them, in the game's album, one at a time and never over another file:
//  - Save: a file made here (the camera's own photos when LIV isn't working) into the album. On the
//    headset that's LIV's own way (its NativeGallery bridge to Android's MediaStore); elsewhere a copy
//    into <Videos|Pictures>/<album>, under a free name. The file is removed once it's in.
//  - At start-up (a while in, so nothing of this run is touched): what an earlier run left behind
//    half-saved (the game quit or crashed while LIV was saving) is rescued into the album; a video
//    cut off before its index (no 'moov') can't play, so it's dropped instead.
// LIV's own saves: the shipped build's LIV was patched so that FileUtility.CopyToGallery handed every
// recording and photo to GillaGallery (FileUtility.CopyToGalleryOverride, with LIV's own way kept as
// CopyToGalleryLiv). Stock LCK 1.4.7 has neither and saves straight into the gallery itself; Begin
// hands off only where the patched hook is there (HandingOff says whether it is).
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Liv.Lck.Utilities;
using Liv.NativeGalleryBridge;
using UnityEngine;

public static class GillaGallery
{
    public static string RootForTest;
    public static TimeSpan TryAgainAfter = TimeSpan.FromSeconds(30);

    private static readonly Queue<Action> queue = new Queue<Action>();
    private static bool working;
    private static int saved;
    private static int failed;
    private static int rescued;
    private static int dropped;
    private static int busy;
    private static int handedOff;
    private static string lastWhere = "";
    private static string lastTrouble = "";
    private static string root;
    private static Timer rescueLater;
    private static SynchronizationContext main;
    private static DateTime startedUtc = DateTime.MinValue;
    private static readonly Dictionary<string, Job> jobs = new Dictionary<string, Job>();

    private enum Kind
    {
        Other,
        Video,
        Image
    }

    private sealed class Job
    {
        public Task<bool> task;
        public Action<bool, string> told;
        public bool finished;
        public bool ok;
        public string where;
    }

    public static string LastWhere { get { return lastWhere; } }
    public static string LastTrouble { get { return lastTrouble; } }
    public static int Saved { get { return saved; } }
    public static int Failed { get { return failed; } }
    public static int Rescued { get { return rescued; } }
    public static int Dropped { get { return dropped; } }
    public static int Busy { get { return busy; } }
    public static int HandedOff { get { return handedOff; } }

    // Where files wait while they're on their way to the gallery.
    public static string Halfway
    {
        get
        {
            if (root == null) root = Path.Combine(Application.persistentDataPath, "GillaGallery");
            return root;
        }
    }

    public static string Album
    {
        get
        {
            try
            {
                string a = Liv.Lck.Settings.LckSettings.Instance.RecordingAlbumName;
                if (!string.IsNullOrEmpty(a)) return a;
            }
            catch (Exception) { }
            return "Gilla";
        }
    }

    public static string Prefix
    {
        get
        {
            try
            {
                string p = Liv.Lck.Settings.LckSettings.Instance.RecordingFilenamePrefix;
                if (!string.IsNullOrEmpty(p)) return p;
            }
            catch (Exception) { }
            return "Gilla";
        }
    }

    // Whether LIV's saves come here (only with the shipped build's patched LIV).
    public static bool HandingOff { get; private set; }

    private static MethodInfo livsCopy;

    // The patched LIV's hook: Func<file, album, done, Task>, set to Save. A no-op with stock LCK.
    private static void HandOff()
    {
        HandingOff = false;
        livsCopy = null;
        try
        {
            const BindingFlags any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Type fu = typeof(FileUtility);
            FieldInfo hook = fu.GetField("CopyToGalleryOverride", any);
            PropertyInfo hookProp = hook == null ? fu.GetProperty("CopyToGalleryOverride", any) : null;
            Type hookType = hook != null ? hook.FieldType : hookProp != null ? hookProp.PropertyType : null;
            livsCopy = fu.GetMethod("CopyToGalleryLiv", any, null, new Type[] { typeof(string), typeof(string), typeof(Action<bool, string>) }, null);
            if (hookType != typeof(Func<string, string, Action<bool, string>, Task>) || livsCopy == null) return;
            Func<string, string, Action<bool, string>, Task> mine = (file, album, done) => Save(file, album, done);
            if (hook != null) hook.SetValue(null, mine);
            else if (hookProp.CanWrite) hookProp.SetValue(null, mine);
            else return;
            HandingOff = true;
            Debug.Log("[GillaGallery] LIV's saves come here");
        }
        catch (Exception e)
        {
            HandingOff = false;
            Debug.LogWarning("[GillaGallery] couldn't take LIV's saves: " + e.Message);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Begin()
    {
        HandOff();
        main = SynchronizationContext.Current;
        startedUtc = DateTime.UtcNow - TimeSpan.FromSeconds(Time.realtimeSinceStartupAsDouble) - TimeSpan.FromSeconds(5);
        string temporary = Application.temporaryCachePath;
        string halfway = Halfway;
        string prefix = Prefix;
        string album = Album;
        if (rescueLater != null) rescueLater.Dispose();
        rescueLater = new Timer(_ =>
        {
            List<string> left = FindLeftovers(temporary, halfway, prefix);
            if (left.Count > 0) Enqueue(() => Rescue(left, album, halfway));
        }, null, TryAgainAfter, Timeout.InfiniteTimeSpan);
    }

    // Into the album. done(ok, where-or-why) comes on the main thread; the task says ok too.
    public static Task<bool> Save(string file, string album, Action<bool, string> done)
    {
        if (string.IsNullOrEmpty(file) || !File.Exists(file))
        {
            Tell(done, false, "NOTHING TO SAVE");
            return Task.FromResult(false);
        }
        if (string.IsNullOrEmpty(album)) album = Album;
        string key = KeyOf(file);
        Job job;
        lock (jobs)
        {
            if (jobs.TryGetValue(key, out job) && !job.finished)
            {
                job.told += done;
                return job.task;
            }
            job = new Job();
            job.told = done;
            jobs[key] = job;
        }
        TaskCompletionSource<bool> result = new TaskCompletionSource<bool>();
        job.task = result.Task;
        Interlocked.Increment(ref busy);
        Action<bool, string> finish = (ok, where) =>
        {
            lock (jobs)
            {
                if (job.finished) return;
                job.finished = true;
                job.ok = ok;
                job.where = where;
                jobs.Remove(key);
            }
            Interlocked.Decrement(ref busy);
            if (ok)
            {
                Interlocked.Increment(ref saved);
                lastWhere = where ?? "";
            }
            else
            {
                Interlocked.Increment(ref failed);
                lastTrouble = where ?? "";
            }
            result.TrySetResult(ok);
            Tell(job.told, ok, where);
        };
        if (Application.platform == RuntimePlatform.Android)
        {
            if (main != null) main.Post(_ => LivsOwnWay(file, album, finish), null);
            else LivsOwnWay(file, album, finish);
        }
        else
        {
            Enqueue(() =>
            {
                string where;
                bool ok = SaveNow(file, album, out where);
                finish(ok, where);
            });
        }
        return result.Task;
    }

    private static void Tell(Action<bool, string> done, bool ok, string where)
    {
        if (done == null) return;
        Action call = () =>
        {
            try { done(ok, where); }
            catch (Exception e) { Debug.LogException(e); }
        };
        if (main != null && SynchronizationContext.Current != main) main.Post(_ => call(), null);
        else call();
    }

    private static string KeyOf(string file)
    {
        try { return Path.GetFullPath(file).ToLowerInvariant(); }
        catch (Exception) { return file.ToLowerInvariant(); }
    }

    // How many files have been handed to the gallery so far: wait (a little) for one more.
    public static bool WaitForHandOff(int before, int ms)
    {
        int waited = 0;
        while (handedOff <= before && waited < ms)
        {
            Thread.Sleep(10);
            waited += 10;
        }
        return handedOff > before;
    }

    // Android: LIV's NativeGallery bridge (MediaStore), as LIV saves its own.
    private static async void LivsOwnWay(string file, string album, Action<bool, string> done)
    {
        bool told = false;
        object gate = new object();
        Action<bool, string> once = (ok, where) =>
        {
            lock (gate)
            {
                if (told) return;
                told = true;
            }
            done(ok, where);
        };
        try
        {
            // The patched LIV's own copy (it deletes LIV's temporary files once the gallery has it).
            if (livsCopy != null && HandingOff)
            {
                Action<bool, string> livSaid = (ok, path) =>
                {
                    Interlocked.Increment(ref handedOff);
                    once(ok, ok ? path : "THE GALLERY WOULDN'T TAKE IT");
                };
                Task copying = livsCopy.Invoke(null, new object[] { file, album, livSaid }) as Task;
                if (copying != null) await copying;
                return;
            }
            bool video = KindOf(file) == Kind.Video;
            string name = Path.GetFileName(file);
            NativeGallery.MediaSaveCallback said = (ok, path) =>
            {
                Interlocked.Increment(ref handedOff);
                if (ok) Delete(file);
                once(ok, ok ? path : "THE GALLERY WOULDN'T TAKE IT");
            };
            NativeGallery.Permission p = video
                ? await NativeGallery.SaveVideoToGallery(file, album, name, said)
                : await NativeGallery.SaveImageToGallery(file, album, name, said);
            if (p != NativeGallery.Permission.Granted) once(false, "NO PERMISSION FOR THE GALLERY");
        }
        catch (Exception e)
        {
            once(false, e.Message);
        }
    }

    private static bool SaveNow(string file, string album, out string where)
    {
        string why;
        string put = Put(file, album, out why);
        if (put != null)
        {
            where = put;
            Interlocked.Increment(ref handedOff);
            return true;
        }
        where = why;
        return false;
    }

    private static Kind KindOf(string file)
    {
        string ext = (Path.GetExtension(file) ?? "").ToLowerInvariant();
        if (ext == ".mp4" || ext == ".mov" || ext == ".webm") return Kind.Video;
        if (ext == ".jpg" || ext == ".jpeg" || ext == ".png") return Kind.Image;
        return Kind.Other;
    }

    // Desktop: <Videos or Pictures>/<album>/<a free name>.
    private static string Put(string file, string album, out string why)
    {
        string dir = RootForTest;
        if (string.IsNullOrEmpty(dir))
        {
            try
            {
                dir = Environment.GetFolderPath(KindOf(file) == Kind.Video ? Environment.SpecialFolder.MyVideos : Environment.SpecialFolder.MyPictures);
            }
            catch (Exception) { dir = null; }
            if (string.IsNullOrEmpty(dir)) dir = Application.persistentDataPath;
        }
        return PutInFolder(file, Path.Combine(dir, album), Path.GetFileName(file), out why);
    }

    private static string PutInFolder(string file, string dir, string name, out string why)
    {
        why = "";
        try
        {
            Directory.CreateDirectory(dir);
            string dest = FreeName(dir, name);
            File.Copy(file, dest, false);
            Delete(file);
            RemoveIfEmpty(Path.GetDirectoryName(file));
            return dest;
        }
        catch (Exception e)
        {
            why = e.Message;
            return null;
        }
    }

    // name, or name (2), name (3)... whichever isn't there yet.
    private static string FreeName(string folder, string name)
    {
        string path = Path.Combine(folder, name);
        if (!File.Exists(path)) return path;
        string stem = Path.GetFileNameWithoutExtension(name);
        string ext = Path.GetExtension(name);
        for (int i = 2; i < 10000; i++)
        {
            path = Path.Combine(folder, stem + " (" + i + ")" + ext);
            if (!File.Exists(path)) return path;
        }
        return Path.Combine(folder, stem + "_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ext);
    }

    private static void Delete(string file)
    {
        try
        {
            if (File.Exists(file)) File.Delete(file);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaGallery] couldn't remove " + file + ": " + e.Message);
        }
    }

    // Only our own staging folder goes away when empty (never LIV's or the system's).
    private static void RemoveIfEmpty(string dir)
    {
        try
        {
            if (string.IsNullOrEmpty(dir) || root == null) return;
            if (!string.Equals(Path.GetFullPath(dir).TrimEnd('/', '\\'), Path.GetFullPath(root).TrimEnd('/', '\\'), StringComparison.OrdinalIgnoreCase)) return;
            if (Directory.Exists(dir) && Directory.GetFileSystemEntries(dir).Length == 0) Directory.Delete(dir);
        }
        catch (Exception) { }
    }

    // One job after another, off the main thread.
    private static void Enqueue(Action work)
    {
        lock (queue)
        {
            queue.Enqueue(work);
            if (working) return;
            working = true;
        }
        ThreadPool.QueueUserWorkItem(_ => Work());
    }

    private static void Work()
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
            try { next(); }
            catch (Exception e) { lastTrouble = e.Message; }
        }
    }

    // What earlier runs left: LIV's temporary files with the game's prefix, and anything in our own
    // staging folder; oldest first. Nothing written since this run began.
    public static List<string> FindLeftovers(string temporary, string halfway, string prefix)
    {
        SortedDictionary<string, string> byName = new SortedDictionary<string, string>(StringComparer.Ordinal);
        Look(temporary, true, prefix, byName);
        Look(halfway, false, prefix, byName);
        List<string> found = new List<string>(byName.Values);
        found.Sort((a, b) =>
        {
            DateTime ta, tb;
            try { ta = File.GetLastWriteTimeUtc(a); } catch (Exception) { ta = DateTime.MinValue; }
            try { tb = File.GetLastWriteTimeUtc(b); } catch (Exception) { tb = DateTime.MinValue; }
            int c = ta.CompareTo(tb);
            return c != 0 ? c : string.CompareOrdinal(a, b);
        });
        return found;
    }

    private static void Look(string dir, bool livsTemporary, string prefix, SortedDictionary<string, string> byName)
    {
        try
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            string[] files = Directory.GetFiles(dir);
            for (int i = 0; i < files.Length; i++)
            {
                string f = files[i];
                string name = Path.GetFileName(f);
                if (KindOf(f) == Kind.Other) continue;
                if (livsTemporary && !name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                if (SizeOf(f) <= 0) continue;
                DateTime at;
                try { at = File.GetLastWriteTimeUtc(f); } catch (Exception) { continue; }
                if (at >= startedUtc) continue;
                if (!byName.ContainsKey(name)) byName[name] = f;
            }
        }
        catch (Exception) { }
    }

    private static long SizeOf(string f)
    {
        try { return new FileInfo(f).Length; }
        catch (Exception) { return -1; }
    }

    // Into the album with each leftover that can still be watched; the rest is thrown away.
    public static int Rescue(List<string> leftovers, string album, string halfway)
    {
        if (leftovers == null) return 0;
        int sent = 0;
        for (int i = 0; i < leftovers.Count; i++)
        {
            string f = leftovers[i];
            if (!File.Exists(f)) continue;
            if (KindOf(f) == Kind.Video && !HasIndex(f))
            {
                Debug.Log("[GillaGallery] dropped a video cut off before it was finished: " + Path.GetFileName(f));
                Delete(f);
                Interlocked.Increment(ref dropped);
                continue;
            }
            sent++;
            Save(f, album, (ok, where) =>
            {
                if (ok)
                {
                    Interlocked.Increment(ref rescued);
                    Debug.Log("[GillaGallery] rescued an earlier recording into the gallery: " + where);
                }
            });
        }
        RemoveIfEmpty(halfway);
        return sent;
    }

    // An MP4 can play only with its index (the 'moov' box): a top-level walk of its boxes.
    public static bool HasIndex(string path)
    {
        try
        {
            using (FileStream s = File.OpenRead(path))
            {
                long length = s.Length;
                long at = 0;
                byte[] head = new byte[16];
                while (at + 8 <= length)
                {
                    s.Position = at;
                    if (!ReadAll(s, head, 0, 8)) return false;
                    long size = ((long)head[0] << 24) | ((long)head[1] << 16) | ((long)head[2] << 8) | head[3];
                    string type = Encoding.ASCII.GetString(head, 4, 4);
                    if (size == 1)
                    {
                        if (!ReadAll(s, head, 8, 8)) return false;
                        size = 0;
                        for (int i = 8; i < 16; i++) size = (size << 8) | head[i];
                    }
                    else if (size == 0)
                    {
                        size = length - at;
                    }
                    if (type == "moov") return true;
                    if (size < 8) return false;
                    at += size;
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
            if (got <= 0) return false;
            at += got;
            count -= got;
        }
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        if (rescueLater != null) rescueLater.Dispose();
        rescueLater = null;
        lock (queue) queue.Clear();
        lock (jobs) jobs.Clear();
        saved = failed = rescued = dropped = busy = handedOff = 0;
        lastWhere = "";
        lastTrouble = "";
        RootForTest = null;
    }
}

// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// In the shipped game this compared the game's own code in memory with the same bytes in the APK, page
// by page (/proc/self/maps, /proc/self/pagemap for pages that had been written to, /proc/self/smaps
// Private_Dirty as a fallback, pread on /proc/self/mem), looked for frida-style trampolines at libc's
// entry points and at the game's own entries (an LDR/BR to code outside a trusted library), and listed
// executable code mapped in from other apps. GillaIntegrity refused rooms on what it found.
//
// Restored project (no integrity enforcement): the parsers and the comparison itself are real (they
// work on whatever delegates they are given, so they can be tested), but the "this game" entry points
// read nothing: no maps, no pagemap, no memory, no native calls. They answer "not checked".
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

public static class GillaCodeCheck
{
    // Said by every entry point that would have looked at this process.
    private const string Off = "not checked in this build";

    private static readonly string[] trustedRoots = { "/system/", "/apex/", "/vendor/", "/product/", "/system_ext/", "/odm/" };
    private static readonly string[] codeRoots = { "/data/app/", "/data/data/", "/data/user/", "/data/local/", "/sdcard/", "/storage/" };
    private static readonly string[] codePackages = { "com.android.", "com.google.android.", "com.oculus.", "com.meta." };

    private static string[] TrustedRoots { get { return trustedRoots; } }
    private static string[] CodeRoots { get { return codeRoots; } }
    private static string[] CodePackages { get { return codePackages; } }

    // One line of /proc/self/maps.
    public struct Mapping
    {
        public ulong start;
        public ulong end;
        public ulong offset;
        public string perms;
        public string path;

        public bool Readable { get { return perms != null && perms.Length > 0 && perms[0] == 'r'; } }
        public bool Writable { get { return perms != null && perms.Length > 1 && perms[1] == 'w'; } }
        public bool Executable { get { return perms != null && perms.Length > 2 && perms[2] == 'x'; } }
        // The file it maps (null for anonymous memory and [special] regions).
        public string File { get { return NoFile(path) ? null : path; } }
    }

    public delegate bool PagemapRead(ulong firstPage, int count, ulong[] into);
    public delegate bool MemoryRead(ulong address, byte[] into, int count);
    public delegate int FileRead(string path, long offset, byte[] into, int count);

    public sealed class Result
    {
        public string changed;              // what changed (null: nothing)
        public List<string> changes = new List<string>();
        public List<string> told = new List<string>();
        public string how;                  // "pagemap", "smaps", "all pages" or why it couldn't
        public int mappings;
        public int pages;
        public string pagemapProblem;
    }

    // /proc/self/pagemap: one 64-bit entry per page.
    private sealed class Pagemap : IDisposable
    {
        public FileStream stream;
        public int fd = -1;
        public int way;
        public byte[] raw;
        public string Problem;

        public bool Read(ulong first, int count, ulong[] into)
        {
            if (stream == null)
            {
                Problem = Off;
                return false;
            }
            int bytes = count * 8;
            if (raw == null || raw.Length < bytes) raw = new byte[bytes];
            try
            {
                stream.Seek((long)(first * 8UL), SeekOrigin.Begin);
                int got = 0;
                while (got < bytes)
                {
                    int n = stream.Read(raw, got, bytes - got);
                    if (n <= 0) break;
                    got += n;
                }
                if (got < bytes)
                {
                    Problem = "pagemap read short";
                    return false;
                }
            }
            catch (Exception e)
            {
                Problem = e.GetType().Name;
                return false;
            }
            return Decode(count, into);
        }

        private bool Decode(int count, ulong[] into)
        {
            if (into == null || into.Length < count) return false;
            for (int i = 0; i < count; i++) into[i] = BitConverter.ToUInt64(raw, i * 8);
            return true;
        }

        public void Dispose()
        {
            if (stream != null) stream.Dispose();
            stream = null;
        }
    }

    // Executable code from outside the game (what, a key to tell it again, whether it surely isn't the system's).
    public struct ForeignPiece
    {
        public string what;
        public string key;
        public bool strong;
        public int count;
    }

    // ---- /proc/self/maps ----

    // "7f12340000-7f12350000 r-xp 00001000 fd:01 1234   /path/lib.so"
    public static bool ParseMapsLine(string line, out Mapping m)
    {
        m = default(Mapping);
        if (string.IsNullOrEmpty(line)) return false;
        string[] f = line.Split(new[] { ' ', '\t' }, 6, StringSplitOptions.RemoveEmptyEntries);
        if (f.Length < 5) return false;
        int dash = f[0].IndexOf('-');
        if (dash <= 0) return false;
        ulong start, end, offset;
        if (!Hex(f[0].Substring(0, dash), out start) || !Hex(f[0].Substring(dash + 1), out end) || end < start) return false;
        if (!Hex(f[2], out offset)) return false;
        m.start = start;
        m.end = end;
        m.offset = offset;
        m.perms = f[1];
        m.path = f.Length > 5 ? f[5].Trim() : "";
        return true;
    }

    private static bool Hex(string s, out ulong v)
    {
        return ulong.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v);
    }

    // A pagemap entry for a page that is present and no longer the file's (copied on write: it was written to).
    public static bool PageWritten(ulong entry)
    {
        bool present = (entry >> 63) != 0;
        bool filePage = ((entry >> 61) & 1UL) != 0;
        return present && !filePage;
    }

    public static bool NoFile(string path)
    {
        return string.IsNullOrEmpty(path) || path[0] == '[' || path.StartsWith("/dev/", StringComparison.Ordinal) || path.StartsWith("anon_inode", StringComparison.Ordinal);
    }

    // ---- /proc/self/smaps: written bytes per mapping ----

    public static Dictionary<ulong, long> SmapsWrittenBytes(Stream smaps, HashSet<ulong> starts, byte[] buffer)
    {
        Dictionary<ulong, long> kb = new Dictionary<ulong, long>();
        if (smaps == null || buffer == null || buffer.Length < 256) return kb;
        byte[] dirtyKey = DirtyKey();
        byte[] anonKey = AnonKey();
        ulong current = 0;
        bool wanted = false;
        byte[] line = new byte[512];
        int lineLength = 0;
        int n;
        while ((n = smaps.Read(buffer, 0, buffer.Length)) > 0)
        {
            for (int i = 0; i < n; i++)
            {
                byte c = buffer[i];
                if (c == (byte)'\n')
                {
                    SmapsLine(line, 0, lineLength, kb, starts, ref current, ref wanted, dirtyKey, anonKey);
                    lineLength = 0;
                }
                else if (lineLength < line.Length)
                {
                    line[lineLength++] = c;
                }
            }
        }
        if (lineLength > 0) SmapsLine(line, 0, lineLength, kb, starts, ref current, ref wanted, dirtyKey, anonKey);
        return kb;
    }

    public static byte[] DirtyKey()
    {
        return Encoding.ASCII.GetBytes("Private_Dirty:");
    }

    public static byte[] AnonKey()
    {
        return Encoding.ASCII.GetBytes("Anonymous:");
    }

    private static void SmapsLine(byte[] b, int s, int e, Dictionary<ulong, long> kb, HashSet<ulong> starts, ref ulong current, ref bool wanted, byte[] dirtyKey, byte[] anonKey)
    {
        if (e <= s) return;
        // A mapping's header starts with its hex range; a field line with a capital letter.
        byte first = b[s];
        bool hexStart = (first >= (byte)'0' && first <= (byte)'9') || (first >= (byte)'a' && first <= (byte)'f');
        if (hexStart)
        {
            int dash = s;
            while (dash < e && b[dash] != (byte)'-') dash++;
            ulong start;
            if (dash < e && Hex(Encoding.ASCII.GetString(b, s, dash - s), out start))
            {
                current = start;
                wanted = starts == null || starts.Contains(start);
            }
            return;
        }
        if (!wanted) return;
        bool dirty = KeyAt(b, s, e, dirtyKey);
        bool anon = !dirty && KeyAt(b, s, e, anonKey);
        if (!dirty && !anon) return;
        int at = s + (dirty ? dirtyKey.Length : anonKey.Length);
        long value = 0;
        while (at < e && b[at] == (byte)' ') at++;
        while (at < e && b[at] >= (byte)'0' && b[at] <= (byte)'9')
        {
            value = value * 10 + (b[at] - (byte)'0');
            at++;
        }
        long had;
        kb.TryGetValue(current, out had);
        if (value > had) kb[current] = value;
    }

    private static bool KeyAt(byte[] b, int s, int e, byte[] key)
    {
        if (e - s < key.Length) return false;
        for (int i = 0; i < key.Length; i++)
        {
            if (b[s + i] != key[i]) return false;
        }
        return true;
    }

    public static Dictionary<ulong, long> SmapsWritten(string smaps, HashSet<ulong> starts)
    {
        try
        {
            using (FileStream f = new FileStream(smaps, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                return SmapsWrittenBytes(f, starts, new byte[16384]);
        }
        catch (Exception)
        {
            return new Dictionary<ulong, long>();
        }
    }

    // ---- the comparison ----

    // Compares the game's own executable mappings ("ours": file names) with their files, using the
    // pagemap (only written pages) or smaps (only mappings with written bytes) to keep it short.
    public static Result Check(List<Mapping> maps, string[] ours, int pageSize, PagemapRead pagemap, Func<HashSet<ulong>, Dictionary<ulong, long>> smapsWritten, MemoryRead memory, FileRead file)
    {
        Result r = new Result();
        if (maps == null || ours == null || memory == null || file == null || pageSize <= 0)
        {
            r.how = "nothing to compare";
            return r;
        }
        List<Mapping> code = new List<Mapping>();
        for (int i = 0; i < maps.Count; i++)
        {
            Mapping c = maps[i];
            if (!c.Executable || c.File == null) continue;
            if (Array.Exists(ours, x => c.path.EndsWith("/" + x, StringComparison.Ordinal))) code.Add(c);
        }
        r.mappings = code.Count;
        byte[] a = new byte[pageSize];
        byte[] b = new byte[pageSize];
        int unread = 0;
        Dictionary<ulong, long> written = null;
        if (pagemap == null && smapsWritten != null)
        {
            HashSet<ulong> starts = new HashSet<ulong>();
            for (int i = 0; i < code.Count; i++) starts.Add(code[i].start);
            written = smapsWritten(starts);
        }
        r.how = pagemap != null ? "pagemap" : written != null ? "smaps" : "all pages";
        ulong[] entries = new ulong[64];
        for (int i = 0; i < code.Count; i++)
        {
            Mapping m = code[i];
            ulong pages = (m.end - m.start) / (ulong)pageSize;
            if (written != null)
            {
                long kb;
                if (!written.TryGetValue(m.start, out kb) || kb == 0) continue;
            }
            for (ulong p = 0; p < pages; p += 64)
            {
                int count = (int)Math.Min(64UL, pages - p);
                if (pagemap != null)
                {
                    if (!pagemap((m.start / (ulong)pageSize) + p, count, entries))
                    {
                        r.pagemapProblem = "pagemap unreadable";
                        Compare(m, p, count, pageSize, memory, file, a, b, r.changes, ref unread);
                        r.pages += count;
                        continue;
                    }
                    for (int k = 0; k < count; k++)
                    {
                        if (!PageWritten(entries[k])) continue;
                        Compare(m, p + (ulong)k, 1, pageSize, memory, file, a, b, r.changes, ref unread);
                        r.pages++;
                    }
                }
                else
                {
                    Compare(m, p, count, pageSize, memory, file, a, b, r.changes, ref unread);
                    r.pages += count;
                }
            }
        }
        if (r.changes.Count > 0)
        {
            r.changed = string.Join(", ", r.changes.ToArray());
            r.told.AddRange(r.changes);
        }
        if (unread > 0) r.how += " (" + Pages(unread) + " unread)";
        return r;
    }

    private static string Pages(int n)
    {
        return n == 1 ? "1 page" : n.ToString(CultureInfo.InvariantCulture) + " pages";
    }

    private static void Compare(Mapping m, ulong p, int count, int pageSize, MemoryRead memory, FileRead file, byte[] a, byte[] b, List<string> changed, ref int unread)
    {
        for (int i = 0; i < count; i++)
        {
            ulong page = p + (ulong)i;
            ulong address = m.start + page * (ulong)pageSize;
            long offset = (long)(m.offset + page * (ulong)pageSize);
            if (!memory(address, a, pageSize))
            {
                unread++;
                continue;
            }
            int got = file(m.path, offset, b, pageSize);
            if (got <= 0)
            {
                unread++;
                continue;
            }
            for (int k = 0; k < got; k++)
            {
                if (a[k] == b[k]) continue;
                string what = Path.GetFileName(m.path) + "+0x" + (offset + k).ToString("x", CultureInfo.InvariantCulture);
                if (!changed.Contains(what)) changed.Add(what);
                break;
            }
        }
    }

    // Entry points (addresses) whose first bytes differ from the file's.
    public static string EntriesChanged(List<Mapping> maps, ulong[] entries, int count, MemoryRead memory, FileRead file, ref int compared)
    {
        if (maps == null || entries == null || memory == null || file == null) return null;
        byte[] a = new byte[16];
        byte[] b = new byte[16];
        for (int i = 0; i < count && i < entries.Length; i++)
        {
            ulong at = entries[i];
            for (int k = 0; k < maps.Count; k++)
            {
                Mapping m = maps[k];
                if (at < m.start || at + 16 > m.end || m.File == null) continue;
                if (!memory(at, a, 16)) break;
                long offset = (long)(m.offset + (at - m.start));
                if (file(m.path, offset, b, 16) < 16) break;
                compared++;
                for (int j = 0; j < 16; j++)
                {
                    if (a[j] != b[j]) return Path.GetFileName(m.path) + "+0x" + offset.ToString("x", CultureInfo.InvariantCulture);
                }
                break;
            }
        }
        return null;
    }

    // Entry points that jump (LDR x16/x17 + BR, or B) to code outside a trusted library: a frida-style hook.
    public static string FridaHooks(List<Mapping> maps, ulong[] entries, int count, MemoryRead memory, FileRead file, string package, ref int compared, ref bool notFrida)
    {
        if (maps == null || entries == null || memory == null) return null;
        MemoryRead readable = (address, into, n) => InReadable(maps, address, n) && memory(address, into, n);
        for (int i = 0; i < count && i < entries.Length; i++)
        {
            ulong to = JumpTarget(entries[i], readable, 3);
            if (to == 0 || to == entries[i]) continue;
            compared++;
            string where;
            if (InTrustedLibrary(maps, to, package, out where)) continue;
            return "entry 0x" + entries[i].ToString("x", CultureInfo.InvariantCulture) + " jumps to " + (where ?? ("0x" + to.ToString("x", CultureInfo.InvariantCulture)));
        }
        notFrida = true;
        return null;
    }

    // Where the code at an address ends up going (0: it doesn't jump).
    public static ulong JumpTarget(ulong address, MemoryRead memory, int hops)
    {
        byte[] code = new byte[16];
        ulong at = address;
        for (int hop = 0; hop < hops; hop++)
        {
            if (!memory(at, code, 16)) return hop == 0 ? 0 : at;
            int i = 0;
            uint x = Word(code, 0);
            if (IsLandingPad(x))
            {
                i = 1;
                x = Word(code, 1);
            }
            // B imm26
            if ((x & 0xFC000000u) == 0x14000000u)
            {
                long imm = (x & 0x03FFFFFFu);
                if ((imm & 0x02000000) != 0) imm -= 0x04000000;
                at = (ulong)((long)at + i * 4 + imm * 4);
                continue;
            }
            // LDR Xt, #imm19 (literal) followed by BR Xt
            if ((x & 0xFF000000u) == 0x58000000u && i + 1 < 4)
            {
                uint reg = x & 0x1Fu;
                long imm19 = (x >> 5) & 0x7FFFFu;
                if ((imm19 & 0x40000) != 0) imm19 -= 0x80000;
                if (!IsBr(Word(code, i + 1), reg)) return hop == 0 ? 0 : at;
                ulong literal = (ulong)((long)at + i * 4 + imm19 * 4);
                byte[] target = new byte[8];
                if (!memory(literal, target, 8)) return hop == 0 ? 0 : at;
                at = BitConverter.ToUInt64(target, 0);
                continue;
            }
            return hop == 0 ? 0 : at;
        }
        return at;
    }

    private static uint Word(byte[] code, int i)
    {
        return BitConverter.ToUInt32(code, i * 4);
    }

    // BTI / PACIASP / PACIBSP at the start of a function.
    private static bool IsLandingPad(uint x)
    {
        return (x & 0xFFFFFF3Fu) == 0xD503241Fu || x == 0xD503233Fu || x == 0xD503237Fu;
    }

    private static bool IsBr(uint x, uint reg)
    {
        return x == (0xD61F0000u | (reg << 5));
    }

    private static bool InReadable(List<Mapping> maps, ulong address, int count)
    {
        for (int i = 0; i < maps.Count; i++)
        {
            Mapping m = maps[i];
            if (address >= m.start && address + (ulong)count <= m.end) return m.Readable;
        }
        return false;
    }

    public static bool InTrustedLibrary(List<Mapping> maps, ulong address, string package, out string where)
    {
        where = null;
        if (maps == null) return false;
        for (int i = 0; i < maps.Count; i++)
        {
            Mapping m = maps[i];
            if (address < m.start || address >= m.end) continue;
            where = m.File ?? ("[" + (m.path ?? "anon") + "]");
            if (m.File == null || !m.Executable) return false;
            for (int k = 0; k < trustedRoots.Length; k++)
            {
                if (m.path.StartsWith(trustedRoots[k], StringComparison.Ordinal)) return true;
            }
            return !string.IsNullOrEmpty(package) && AppOf(m.path) == package;
        }
        return false;
    }

    // ---- native access (none in this build) ----

    private static int LibcOpen(string path, int flags)
    {
        return -1;
    }

    private static IntPtr LibcPread(int fd, byte[] buffer, IntPtr count, long offset)
    {
        return new IntPtr(-1);
    }

    private static int LibcClose(int fd)
    {
        return -1;
    }

    private static IntPtr DlOpen(string file, int flags)
    {
        return IntPtr.Zero;
    }

    private static IntPtr DlSym(IntPtr handle, string symbol)
    {
        return IntPtr.Zero;
    }

    // ---- this game (nothing is read in this build) ----

    public static Result CheckThisGame(string[] ours, List<Mapping> maps)
    {
        return new Result { how = Off, mappings = maps != null ? maps.Count : 0 };
    }

    // libc's entry points by name (none read here).
    public static ulong[] LibcEntries(string[] names, out string problem)
    {
        problem = Off;
        return new ulong[0];
    }

    public static string LibcHooksInThisGame(string[] names, List<Mapping> maps, string package, out string problem, ref int compared, ref bool notFrida)
    {
        problem = Off;
        return null;
    }

    private static int FileBytes(Dictionary<string, FileStream> files, string path, long offset, byte[] into, int count)
    {
        if (files == null || string.IsNullOrEmpty(path)) return 0;
        try
        {
            FileStream f;
            if (!files.TryGetValue(path, out f))
            {
                f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                files[path] = f;
            }
            f.Seek(offset, SeekOrigin.Begin);
            int got = 0;
            while (got < count)
            {
                int n = f.Read(into, got, count - got);
                if (n <= 0) break;
                got += n;
            }
            return got;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    // Executable file mappings from outside the system and the game ("ours": its folders).
    public static List<ForeignPiece> ForeignCode(List<Mapping> maps, List<string> ours)
    {
        List<ForeignPiece> pieces = new List<ForeignPiece>();
        if (maps == null) return pieces;
        Dictionary<string, int> at = new Dictionary<string, int>();
        for (int i = 0; i < maps.Count; i++)
        {
            Mapping m = maps[i];
            string path = m.File;
            if (!m.Executable || path == null) continue;
            bool trusted = false;
            for (int k = 0; k < trustedRoots.Length && !trusted; k++) trusted = path.StartsWith(trustedRoots[k], StringComparison.Ordinal);
            if (trusted || GillaIntegrity.InOwnFolders(path, ours)) continue;
            string app = AppOf(path);
            bool known = false;
            if (app != null)
            {
                for (int k = 0; k < codePackages.Length && !known; k++) known = app.StartsWith(codePackages[k], StringComparison.Ordinal);
            }
            bool strong = false;
            for (int k = 0; k < codeRoots.Length && !strong; k++) strong = path.StartsWith(codeRoots[k], StringComparison.Ordinal);
            strong &= !known;
            string key = app ?? path;
            int index;
            if (at.TryGetValue(key, out index))
            {
                ForeignPiece p = pieces[index];
                p.count++;
                pieces[index] = p;
                continue;
            }
            at[key] = pieces.Count;
            pieces.Add(new ForeignPiece { what = app != null ? app + " (" + Path.GetFileName(path) + ")" : path, key = key, strong = strong, count = 1 });
        }
        return pieces;
    }

    // The app package a path belongs to ("/data/app/~~x/com.foo-y/lib/arm64/a.so" -> "com.foo").
    public static string AppOf(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        string[] parts = path.Split('/');
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i];
            if (p.Length == 0 || p.StartsWith("~~", StringComparison.Ordinal) || p.IndexOf('.') <= 0) continue;
            if (i == 0 || (parts[i - 1] != "app" && parts[i - 1] != "data" && parts[i - 1] != "0" && !parts[i - 1].StartsWith("~~", StringComparison.Ordinal))) continue;
            int dash = p.LastIndexOf('-');
            return dash > 0 ? p.Substring(0, dash) : p;
        }
        return null;
    }

    // What foreign code is new since start ("" when nothing).
    public static string ForeignSince(List<ForeignPiece> atStart, List<ForeignPiece> now)
    {
        if (now == null || now.Count == 0) return "";
        HashSet<string> before = new HashSet<string>();
        if (atStart != null)
        {
            for (int i = 0; i < atStart.Count; i++) before.Add(atStart[i].key);
        }
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < now.Count; i++)
        {
            if (before.Contains(now[i].key)) continue;
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(now[i].what);
        }
        return sb.ToString();
    }
}

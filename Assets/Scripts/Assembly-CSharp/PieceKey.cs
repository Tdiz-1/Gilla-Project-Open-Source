// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// PieceKey: which loose piece it is, the same on every headset: its kind, whose (the player or the body), which part,
// and the path of cuts that made it (the uncut part is path 1; a cut's halves are path * 2 + side, so the path's
// highest bit is the root and every bit below it one cut).
using System;

public struct PieceKey : IEquatable<PieceKey>
{
    // RECOVERY: kept for project callers (not in build). The build passes the kind as a literal: 2 for a body's piece
    // (GillaCorpse), 3 for an ape's torn part (Dismemberment); the project's values below differ from that.
    public const byte Ape = 1;
    public const byte Body = 2;
    public const byte Here = 3;

    public byte kind;
    public byte part;
    public int id;
    public int path;

    public PieceKey(byte kind, int id, byte part, int path)
    {
        this.kind = kind;
        this.part = part;
        this.id = id;
        this.path = path;
    }

    // One of the halves a cut makes of it (side 0 or 1).
    public PieceKey Child(int side)
    {
        return new PieceKey(kind, id, part, path * 2 + side);
    }

    // How many cuts made it (the path's bits under its root bit).
    public int Depth
    {
        get
        {
            int d = 0;
            int p = path;
            while (p >= 2)
            {
                p >>= 1;
                d++;
            }
            return d;
        }
    }

    // A kind the build knows (1-4) and a path of at most five cuts (1-63).
    public bool Valid
    {
        get { return (uint)(kind - 1) < 4u && (uint)(path - 1) < 63u; }
    }

    public bool Equals(PieceKey o)
    {
        return kind == o.kind && id == o.id && part == o.part && path == o.path;
    }

    public override bool Equals(object o)
    {
        return o is PieceKey k && kind == k.kind && id == k.id && part == k.part && path == k.path;
    }

    public override int GetHashCode()
    {
        unchecked
        {
            return ((kind * 31 + part) * 1000003 + id) * 31 + path;
        }
    }

    public override string ToString()
    {
        return string.Concat(new string[] { kind.ToString(), ":", id.ToString(), ":", part.ToString(), ":", path.ToString() });
    }
}

// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// The shipped build's later additions (rebuilt from its metadata): how it sits in its holder's hand
// (sent, and glued to the holder's hand on everyone else's screen just before it's drawn), stashes
// (eaten as a stash's: StashedFor, InAStash), where and when it came into the room (FreshDrop,
// ThrownHere) and a room that's gone (WasLive).
using System;
using System.Reflection;
using UnityEngine;
using Fusion;

public partial class GillaItemNet : NetworkBehaviour, IStateAuthorityChanged, IPublicFacingInterface
{
    public GillaItem item;
    private const float GoneFor = 2.5f;
    // Swallowed by this "recycler": it went into a stash (GillaStash), eaten by none of the recyclers.
    public const int InStash = 254;
    private const byte StashMark = InStash + 1;
    private const float FreshFor = 1.5f;
    private int seenEats;
    private float nextClaim;
    private float knockCool;
    private float spawnedAt = -10f;
    private Vector3 lastAt;
    private Vector3 lastVelocity;
    private Vector3 bornAt;
    private bool wasLive;
    private bool glued;
    private bool stashShown;

    [Networked]
    private PlayerRef Holder { get; set; }

    [Networked]
    private PlayerRef LastHolder { get; set; }

    [Networked]
    private NetworkBool Gone { get; set; }

    [Networked]
    private float GoneAt { get; set; }

    [Networked]
    private float Stirred { get; set; }

    [Networked]
    private int Eats { get; set; }

    [Networked]
    private byte EatenBy { get; set; }

    [Networked]
    private PlayerRef PaidTo { get; set; }

    // Which of its holder's hands has it (0: none; 1 left, 2 right, 3 a PC's mouse hand) and how it
    // sits there (from the hand, in the hand's turn).
    [Networked]
    private byte InHand { get; set; }

    [Networked]
    private Vector3 InHandAt { get; set; }

    [Networked]
    private Quaternion InHandTurn { get; set; }

    public bool Live
    {
        get
        {
            if (Object == null)
            {
                return false;
            }
            if (!Object.Runner)
            {
                return false;
            }
            return Object.Runner.Exists(Object);
        }
    }

    // It's been in a room (spawned on the network) at some time.
    public bool WasLive
    {
        get { return wasLive; }
    }

    public bool HeldByOther
    {
        get
        {
            if (Live && Holder != PlayerRef.None)
            {
                return Holder != Runner.LocalPlayer;
            }
            return false;
        }
    }

    // Who holds it (none when no one does, or it's not in a room).
    public PlayerRef HeldBy
    {
        get
        {
            if (Live)
            {
                return Holder;
            }
            return PlayerRef.None;
        }
    }

    // Gone, as the room has it (a recycler's or a stash's, or tidied away).
    public bool GoneInRoom
    {
        get
        {
            if (Live)
            {
                return Gone;
            }
            return false;
        }
    }

    public bool PaysMe
    {
        get
        {
            if (Live)
            {
                return PaidTo == Runner.LocalPlayer;
            }
            return true;
        }
    }

    // The last to hold it was you (or it's not in a room).
    public bool HeldLastByMe
    {
        get
        {
            if (Live)
            {
                return LastHolder == Runner.LocalPlayer;
            }
            return true;
        }
    }

    // How many times it's been eaten (recyclers' and stashes' both).
    public int Swallows
    {
        get
        {
            if (Live)
            {
                return Eats;
            }
            return seenEats;
        }
    }

    // The last to eat it was a stash.
    public bool InAStash
    {
        get
        {
            if (Live)
            {
                return Eats > 0 && EatenBy == StashMark;
            }
            return false;
        }
    }

    // Whether the room has it going into a stash for this player: eaten once more than it had been
    // (eats: how many times it had been, as it went in) by a stash, paid to them.
    public bool StashedFor(PlayerRef player, int eats)
    {
        if (!Live || player.IsNone)
        {
            return false;
        }
        return Eats == eats + 1 && EatenBy == StashMark && PaidTo == player;
    }

    public override void Spawned()
    {
        wasLive = true;
        seenEats = Eats;
        lastAt = transform.position;
        bornAt = transform.position;
        spawnedAt = Time.time;
        // Fusion makes it where the prefab sits (about y 0) and only then puts it where it was spawned, so
        // the height it's lost from (30 m under where it came into the world) is counted from here, not
        // from Awake's: else everything spawned in the deep mines (y -90: a broken ore's drop) went at once.
        if (item != null) item.BornHere();
        if (Object == null || !Object.HasStateAuthority)
        {
            if (Gone)
            {
                item.ShowGone();
            }
            else if (InAStash)
            {
                StashedElsewhere();
            }
        }
    }

    // Just come into the room here (spawned or thrown out of something), and not held since.
    public bool FreshDrop
    {
        get
        {
            if (Time.time - spawnedAt >= FreshFor)
            {
                return false;
            }
            if (Live && LastHolder != PlayerRef.None)
            {
                return false;
            }
            return (transform.position - bornAt).sqrMagnitude < 4f;
        }
    }

    public void TakeOver()
    {
        if (!Live)
        {
            return;
        }
        if (Object.HasStateAuthority)
        {
            return;
        }
        Object.RequestStateAuthority();
    }

    // Thrown out here (out of a backpack, a stash's tray...): it's fresh from here, lost from here,
    // and lies untouched from now.
    public void ThrownHere()
    {
        bornAt = transform.position;
        spawnedAt = Time.time;
        lastAt = transform.position;
        lastVelocity = Vector3.zero;
        knockCool = 0.3f;
        if (item != null)
        {
            item.BornHere();
            item.Hush(0.3f);
        }
        if (Live && Object.HasStateAuthority)
        {
            Stirred = Runner.SimulationTime;
        }
    }

    public void Swallowed(int recycler)
    {
        if (Live && Object != null && Object.HasStateAuthority)
        {
            EatenBy = (byte)(recycler + 1);
            if (recycler == InStash)
            {
                // a stash keeps it for whoever put it in: you
                PaidTo = Runner.LocalPlayer;
            }
            else
            {
                PaidTo = LastHolder == PlayerRef.None ? Runner.LocalPlayer : LastHolder;
            }
            Eats = Eats + 1;
            seenEats = Eats;
        }
    }

    public void StateAuthorityChanged()
    {
        bool auth = Object != null && Object.HasStateAuthority;
        item.AuthorityChanged(auth);
    }

    // Gone in the room, by someone else's doing: gone here too.
    private void GoneElsewhere()
    {
        if (!item.Gone)
        {
            item.ShowGone();
        }
    }

    // Into a stash on someone else's screen: out of sight here (no recycler to watch it go).
    private void StashedElsewhere()
    {
        stashShown = true;
        item.Stashed();
    }

    // Turned away by the stash it went into (GillaItem.Unstashed): it's not a stash's any more.
    internal void Unstash()
    {
        if (Live && Object.HasStateAuthority && EatenBy == StashMark)
        {
            EatenBy = 0;
        }
        stashShown = false;
    }

    public void RemoveFromRoom()
    {
        if (!Live)
        {
            return;
        }
        if (Object.HasStateAuthority)
        {
            Runner.Despawn(Object);
            return;
        }
        Object.RequestStateAuthority();
    }

    public override void FixedUpdateNetwork()
    {
        if (Object == null || !Object.HasStateAuthority)
        {
            return;
        }
        PlayerRef local = Runner.LocalPlayer;
        if (item.Hand < 0)
        {
            Holder = PlayerRef.None;
            InHand = 0;
        }
        else
        {
            Holder = local;
            LastHolder = local;
            InHand = (byte)Mathf.Clamp(item.Hand + 1, 1, 3);
            InHandAt = item.InHandAt;
            InHandTurn = item.InHandTurn;
        }
        float t = Runner.SimulationTime;
        if (item.Gone && !Gone)
        {
            Gone = true;
            GoneAt = t;
        }
        if (!item.Still || Stirred <= 0f)
        {
            Stirred = t;
        }
        GillaItemDirector director = GillaItemDirector.Instance;
        if (!Gone || t - GoneAt < GoneFor)
        {
            if (Gone || !item.Lost)
            {
                if (Gone)
                {
                    return;
                }
                if (item.Worn || item.Parked || item.InAStash)
                {
                    return;
                }
                if (director == null)
                {
                    return;
                }
                if (director.Stays(item))
                {
                    return;
                }
                if (t - Stirred <= director.lasts)
                {
                    return;
                }
                if (!GillaItemDirector.AnyoneNear(transform.position, 8f))
                {
                    Runner.Despawn(Object);
                }
                return;
            }
        }
        Runner.Despawn(Object);
    }

    public override void Render()
    {
        if (Object != null && Object.HasStateAuthority)
        {
            return;
        }
        if (Gone && !item.Gone)
        {
            GoneElsewhere();
        }
        if (stashShown && !Gone && !InAStash)
        {
            stashShown = false;
            item.Unstashed();
        }
        Knock();
        if (Eats == seenEats)
        {
            return;
        }
        seenEats = Eats;
        if (EatenBy == StashMark)
        {
            StashedElsewhere();
            return;
        }
        item.ShowSwallowed();
        GillaRecycler recycler = GillaRecycler.Number(EatenBy - 1);
        if (recycler != null)
        {
            recycler.Watch(item);
        }
    }

    private void Knock()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f)
        {
            return;
        }
        Vector3 pos = transform.position;
        knockCool -= dt;
        Vector3 velocity = (pos - lastAt) / dt;
        if (Holder == PlayerRef.None && !Gone && !glued)
        {
            if (!item.Swallowed && knockCool <= 0f)
            {
                if (lastVelocity.magnitude > 1.2f)
                {
                    float change = (velocity - lastVelocity).magnitude;
                    float angle = Vector3.Angle(lastVelocity, velocity) /* ? */;
                    if (change > 2f && angle < 30f)
                    {
                        GillaItem target = item;
                        knockCool = 0.15f;
                        target.Knock(transform.position, change);
                    }
                }
            }
        }
        lastAt = transform.position;
        lastVelocity = velocity;
    }

    private void OnEnable()
    {
        Application.onBeforeRender += Glue;
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= Glue;
        glued = false;
    }

    // Held by someone else: drawn in their hand as they hold it (not where the network last had it),
    // just before it's drawn.
    private void Glue()
    {
        glued = false;
        if (item == null || !Live || Object.HasStateAuthority)
        {
            return;
        }
        byte hand = InHand;
        if (hand == 0 || Holder == PlayerRef.None || Holder == Runner.LocalPlayer || Gone || item.Gone || item.Swallowed)
        {
            return;
        }
        NetworkApe ape = NetworkApe.Find(Holder);
        if (ape == null)
        {
            return;
        }
        Transform at;
        Vector3 off = InHandAt;
        if (hand == 3)
        {
            at = ape.head;
            off = GillaItem.MouseHandFromEyes + off;
        }
        else
        {
            at = hand == 2 ? ape.rightHand : ape.leftHand;
        }
        if (at == null)
        {
            return;
        }
        Quaternion turn = InHandTurn;
        if (turn.x == 0f && turn.y == 0f && turn.z == 0f && turn.w == 0f)
        {
            turn = Quaternion.identity;
        }
        Vector3 p = at.position + at.rotation * off;
        if ((p - transform.position).sqrMagnitude > 9f)
        {
            return;   // far from where the network has it: not trusted (a hand-over in flight)
        }
        transform.SetPositionAndRotation(p, at.rotation * turn);
        glued = true;
    }

    private void Update()
    {
        if (!Live)
        {
            return;
        }
        if (Object.HasStateAuthority)
        {
            return;
        }
        if (Object.StateAuthority != PlayerRef.None)
        {
            return;
        }
        if (!Runner.IsSharedModeMasterClient)
        {
            return;
        }
        if (Time.unscaledTime < nextClaim)
        {
            return;
        }
        nextClaim = Time.unscaledTime + 1f;
        Object.RequestStateAuthority();
    }
}

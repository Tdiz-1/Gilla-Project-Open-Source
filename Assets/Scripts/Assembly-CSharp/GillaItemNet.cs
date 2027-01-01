// Rebuilt from the decompiled build (IL2CPP, Cpp2IL ISIL + ARM64): logic, order and constants follow the build.
// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// A thing's network side: who holds it and how (glued to the holder's hand on everyone else's screen),
// gone / eaten / stashed as the room has it, and handed between headsets on request (RPC_Ask). A bought
// thing carries its purchase number and buyer (SetProof) so a stash or backpack keeps it as the buyer's.
using System;
using System.Collections.Generic;
using System.Reflection;
using Fusion;
using UnityEngine;

public class GillaItemNet : NetworkBehaviour, IStateAuthorityChanged, IPublicFacingInterface, ILocalPrefabCreated, IRemotePrefabCreated
{
    public enum Maker : byte
    {
        None = 0,
        Game = 1,
        Shop = 2
    }

    public enum Come : byte
    {
        Others = 0,
        Ours = 1,
        HandedOver = 2
    }

    public enum Why : byte
    {
        None = 0,
        Grab = 1,
        Spot = 2,
        Cave = 3,
        Bag = 4
    }

    public enum Step : byte
    {
        Wait = 0,
        Ask = 1,
        Request = 2,
        GiveUp = 3
    }

    public struct Asked
    {
        public Why why;
        public bool loose;
        public bool busy;
        public bool promised;
        public bool askerHere;
        public bool askerMaster;
        public bool onSpot;
        public bool freshDrop;
        public bool askerInCave;
    }

    public GillaItem item;

    // RECOVERY: kept for project callers (not in build). The build's stash eats a thing as recycler -1
    // (EatenBy 0, which is what InAStash reads); GillaStash swallows with this.
    public const int InStash = -1;

    private int seenEats;
    private float nextClaim;
    private float knockCool;
    private float spawnedAt;
    private Vector3 lastAt;
    private Vector3 lastVelocity;
    private Vector3 bornAt;
    private bool wasLive;
    private float heldSince = -1f;
    private PlayerRef givingTo = PlayerRef.None;
    private int givenTick;
    private int heldTick = -1;
    private bool released;
    private float releasedAt = -1f;
    private bool mineWas;
    private Why wantWhy;
    private float wantSince = -1f;
    private float askedAt;
    private float nextRequest;
    private float noneSince = -1f;
    private int asked;
    private Maker madeBy;
    private bool bornHere;
    private bool cameIn;
    private bool handedOver;
    private float bagAgainAt = -1f;
    private bool placeDue;
    private NetworkTransform ownPlace;
    private bool placeQuiet;
    private HandPoser gripped;
    private ToyHold shape;
    private bool shaped;
    private static readonly List<GillaItemNet> here = new List<GillaItemNet>();
    private static float refusedToldAt;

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

    // Which of its holder's hands has it (0 none, 1 left, 2 right) and how it sits there.
    [Networked]
    private byte InHand { get; set; }

    [Networked]
    private Vector3 InHandAt { get; set; }

    [Networked]
    private Quaternion InHandTurn { get; set; }

    // Promised to this player (handed over on their asking).
    [Networked]
    private PlayerRef GivenTo { get; set; }

    [Networked]
    private int ProofNumber { get; set; }

    [Networked]
    private NetworkString<_16> ProofOf { get; set; }

    [Networked]
    private NetworkId PouredFrom { get; set; }

    [Networked]
    private int PouredNumber { get; set; }

    [Networked]
    private byte PouredKind { get; set; }

    [Networked]
    private int OreFrom { get; set; }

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

    public int Swallows
    {
        get
        {
            if (Live)
            {
                return Eats;
            }
            return 0;
        }
    }

    // Eaten last by a stash (recycler -1: EatenBy 0), paid to someone.
    public bool InAStash
    {
        get
        {
            if (Live && Eats >= 1 && EatenBy == 0)
            {
                return PaidTo != PlayerRef.None;
            }
            return false;
        }
    }

    public bool StashedFor(PlayerRef player, int eats)
    {
        if (InAStash && Eats == eats)
        {
            return PaidTo == player;
        }
        return false;
    }

    // The before-spawned hook that marks who made it (the game, the shop).
    public static NetworkRunner.OnBeforeSpawned Made(Maker by, NetworkRunner.OnBeforeSpawned then = null)
    {
        return (NetworkRunner r, NetworkObject o) =>
        {
            if (o != null && o.TryGetComponent(out GillaItemNet net))
            {
                net.madeBy = by;
            }
            then?.Invoke(r, o);
        };
    }

    // Made by the game out of this ore (its vein node).
    public static NetworkRunner.OnBeforeSpawned MadeOre(int from, NetworkRunner.OnBeforeSpawned then = null)
    {
        NetworkRunner.OnBeforeSpawned ore = (NetworkRunner r, NetworkObject o) =>
        {
            if (o != null && o.TryGetComponent(out GillaItemNet net))
            {
                net.OreFrom = from;
            }
            then?.Invoke(r, o);
        };
        return Made(Maker.Game, ore);
    }

    // Owner-made: yours and you're staff, or its state authority's ape is an owner as the server has it.
    public bool OwnersNow
    {
        get
        {
            if (!Live)
            {
                return false;
            }
            if (Object.HasStateAuthority)
            {
                return ModMenuAccess.RowRing;
            }
            PlayerRef sa = Object.StateAuthority;
            if (sa == PlayerRef.None)
            {
                return false;
            }
            // RECOVERY: unsure — the build tests one more thing here (a nullable flag that must have a
            // value) that couldn't be followed; left out.
            NetworkApe ape = NetworkApe.Find(sa);
            if (ape == null)
            {
                return false;
            }
            return ape.OwnerOnServer == true;
        }
    }

    public static Come CameAs(bool bornHere, bool marked, bool cameIn, bool mine, bool prefab)
    {
        Come handed = (cameIn && mine && prefab) ? Come.HandedOver : Come.Others;
        return (bornHere || marked) ? Come.Ours : handed;
    }

    public void LocalPrefabCreated()
    {
        bornHere = true;
    }

    public void RemotePrefabCreated()
    {
        cameIn = true;
    }

    public override void Spawned()
    {
        wasLive = true;
        if (!here.Contains(this))
        {
            here.Add(this);
        }
        seenEats = Eats;
        bornAt = transform.position;
        lastAt = bornAt;
        spawnedAt = Time.time;
        if ((Object == null || !Object.HasStateAuthority) && Gone)
        {
            item.ShowGone();
        }
        mineWas = Object != null && Object.HasStateAuthority;
        noneSince = Object.StateAuthority == PlayerRef.None ? Time.unscaledTime : -1f;
        bool marked = madeBy != Maker.None;
        bool mine = Object.HasStateAuthority;
        handedOver = CameAs(bornHere, marked, cameIn, mine, Object.NetworkTypeId.IsPrefab) == Come.HandedOver;
        bornHere = false;
        cameIn = false;
        madeBy = Maker.None;
        if (handedOver)
        {
            Debug.LogWarning("[GillaItemNet] a " + (item != null ? item.label : name) + " another headset made came as this one's: taken out");
            mineWas = false;
        }
    }

    // Just come into the room (spawned here), never held, and still about where it came in.
    public bool FreshDrop
    {
        get
        {
            if (!Live || Holder != PlayerRef.None || LastHolder != PlayerRef.None || Gone)
            {
                return false;
            }
            if (Time.time - spawnedAt >= 4f)
            {
                return false;
            }
            return (transform.position - bornAt).sqrMagnitude < 0.0625f;
        }
    }

    public void TakeOver()
    {
        if (Live && !Object.HasStateAuthority)
        {
            Want(Why.Grab);
        }
    }

    // A backpack wants it (it went in on this screen).
    public void BagWants()
    {
        if (!Live || Object.HasStateAuthority || wantSince >= 0f)
        {
            return;
        }
        if (Time.unscaledTime - bagAgainAt < 0f)
        {
            return;
        }
        Want(Why.Bag);
    }

    // Put down somewhere by hand: snapped there on everyone's screen next tick.
    public void PlaceHere()
    {
        if (Live && Object.HasStateAuthority)
        {
            placeDue = true;
        }
    }

    private void PlaceNow()
    {
        placeDue = false;
        if (ownPlace == null)
        {
            TryGetComponent(out ownPlace);
        }
        if (ownPlace != null && ownPlace.enabled)
        {
            ownPlace.Teleport(transform.position, transform.rotation);
        }
    }

    public void ThrownHere()
    {
        if (Live && Object.HasStateAuthority)
        {
            LastHolder = Runner.LocalPlayer;
        }
    }

    public void Swallowed(int recycler)
    {
        if (Live && Object.HasStateAuthority)
        {
            EatenBy = (byte)(recycler + 1);
            PaidTo = LastHolder == PlayerRef.None ? Runner.LocalPlayer : LastHolder;
            Eats = Eats + 1;
            seenEats = Eats;
        }
    }

    public void StateAuthorityChanged()
    {
        PlayerRef now = Object.StateAuthority;
        bool mine = Object.HasStateAuthority;
        bool kept = !mineWas || mine;
        mineWas = mine;
        placeDue = false;
        noneSince = now == PlayerRef.None ? Time.unscaledTime : -1f;
        if (mine)
        {
            released = false;
            wantSince = -1f;
            releasedAt = -1f;
            givingTo = PlayerRef.None;
            heldTick = -1;
            StashedElsewhere();
            GoneElsewhere();
        }
        else
        {
            if (!kept)
            {
                Taken();
            }
            released = false;
            releasedAt = -1f;
            givingTo = PlayerRef.None;
        }
        if (mine || now != PlayerRef.None || wantSince < 0f)
        {
            item.AuthorityChanged(mine);
        }
    }

    private void GoneElsewhere()
    {
        if (Gone && !item.Gone)
        {
            item.GoneHere();
        }
    }

    // RECOVERY: unsure — which way the build compares PaidTo with this headset here (taken as: a stash's for
    // someone else).
    private void StashedElsewhere()
    {
        if (InAStash && PaidTo != Runner.LocalPlayer && !item.Gone)
        {
            item.Stashed();
        }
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
        Want(Why.Spot);
    }

    // Held: its own place-sender (NetworkTransform) is quiet but for a pulse every 64 ticks.
    private void QuietWhileHeld(bool held)
    {
        if (ownPlace == null && !TryGetComponent(out ownPlace))
        {
            return;
        }
        if (held)
        {
            placeQuiet = true;
            int tick = Runner != null ? (int)Runner.Tick : 0;
            int id = Object != null && Object.Id.IsValid ? (int)(Object.Id.Raw & 63) : 0;
            // RECOVERY: unsure — as the build has it: switched on at the pulse, then off again if on.
            if (((id + tick) & 63) == 0)
            {
                ownPlace.enabled = true;
            }
            if (ownPlace.enabled)
            {
                ownPlace.enabled = false;
            }
        }
        else if (placeQuiet)
        {
            placeQuiet = false;
            if (!ownPlace.enabled)
            {
                ownPlace.enabled = true;
            }
            ownPlace.Teleport(transform.position, transform.rotation);
        }
    }

    private void SayWhereAgain()
    {
        if (!placeQuiet)
        {
            return;
        }
        placeQuiet = false;
        if (ownPlace != null && !ownPlace.enabled)
        {
            ownPlace.enabled = true;
        }
    }

    public override void FixedUpdateNetwork()
    {
        if (!Object.HasStateAuthority)
        {
            SayWhereAgain();
            return;
        }
        if (handedOver)
        {
            Runner.Despawn(Object);
            return;
        }
        if (released && !ReleaseStuck())
        {
            return;
        }
        if (placeDue)
        {
            PlaceNow();
        }
        PlayerRef me = Runner.LocalPlayer;
        StashedElsewhere();
        GoneElsewhere();
        int hand = item.Hand;
        bool held = true;
        if (hand >= 0)
        {
            Holder = me;
            LastHolder = me;
        }
        else
        {
            Holder = PlayerRef.None;
            if (!item.Worn)
            {
                heldSince = -1f;
                held = false;
            }
        }
        if (held)
        {
            if (heldSince < 0f)
            {
                heldSince = Time.unscaledTime;
            }
        }
        if (Give())
        {
            return;
        }
        InHand = (byte)(hand == 0 ? 1 : (hand == 1 ? 2 : 0));
        if (InHand != 0)
        {
            InHandAt = item.InHandAt;
            InHandTurn = item.InHandTurn;
        }
        QuietWhileHeld((InHand != 0 || item.Worn) && !item.Stuck);
        float t = Runner.SimulationTime;
        if (item.Gone && !Gone)
        {
            Gone = true;
            GoneAt = t;
        }
        if (Stirred <= 0f || (!item.Still && t - Stirred >= 1f))
        {
            Stirred = t;
        }
        GillaItemDirector director = GillaItemDirector.Instance;
        if (Gone && t - GoneAt >= (InAStash ? 1f : 2.5f) && !RoomCutOff(Runner))
        {
            Runner.Despawn(Object);
            return;
        }
        if (!Gone && item.Lost)
        {
            Runner.Despawn(Object);
            return;
        }
        if (Gone)
        {
            return;
        }
        if (director == null || director.Stays(item))
        {
            return;
        }
        if (t - Stirred <= director.lasts)
        {
            return;
        }
        if (GillaItemDirector.Nearest(transform.position) >= 8f)
        {
            Runner.Despawn(Object);
        }
    }

    public override void Render()
    {
        if (Object.HasStateAuthority)
        {
            return;
        }
        SayWhereAgain();
        if (Gone && !item.Gone)
        {
            item.ShowGone();
        }
        Knock();
        if (Eats == seenEats)
        {
            return;
        }
        int was = seenEats;
        int eats = Eats;
        seenEats = eats;
        if (eats > was)
        {
            item.ShowSwallowed();
            GillaRecycler recycler = GillaRecycler.Number(EatenBy - 1);
            if (recycler != null)
            {
                recycler.Watch(item);
            }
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
        if (Holder == PlayerRef.None && !Gone && !item.Swallowed && knockCool <= 0f && lastVelocity.magnitude > 1.2f)
        {
            float change = (velocity - lastVelocity).magnitude;
            if (change > 2f && Vector3.Angle(lastVelocity, velocity) < 30f)
            {
                knockCool = 0.15f;
                item.Knock(transform.position, change);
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
        Grip(null);
    }

    // The holder's fingers take the thing's hold shape (ToyHold) while it's glued in their hand.
    private void Grip(HandPoser fingers)
    {
        if (!shaped)
        {
            shape = GillaHands.ShapeOf(item);
            shaped = true;
        }
        if (shape == null)
        {
            return;
        }
        if (gripped == fingers)
        {
            return;
        }
        if (gripped != null && gripped.heldHold == shape)
        {
            gripped.heldHold = null;
        }
        gripped = fingers;
        if (fingers != null)
        {
            fingers.heldHold = shape;
        }
    }

    // Held by someone else (or thrown by you and not yours yet): drawn where it is in their hand,
    // just before it's drawn.
    private void Glue()
    {
        if (Live && !Object.HasStateAuthority && item.WaitingThrowAt(out Vector3 throwAt, out Quaternion throwTurn))
        {
            Grip(null);
            transform.SetPositionAndRotation(throwAt, throwTurn);
            return;
        }
        if (!Live || Object.HasStateAuthority || Holder == PlayerRef.None || InHand == 0 || item.Gone || item.Swallowed || item.Stuck)
        {
            Grip(null);
            return;
        }
        NetworkApe ape = NetworkApe.Find(Holder);
        Transform h = ape != null ? (InHand == 2 ? ape.rightHand : ape.leftHand) : null;
        if (h == null)
        {
            Grip(null);
            return;
        }
        Grip(InHand == 2 ? ape.fingersR : ape.fingersL);
        Quaternion q = InHandTurn;
        if (q.x == 0f && q.y == 0f && q.z == 0f && q.w == 0f)
        {
            return;
        }
        transform.SetPositionAndRotation(h.position + h.rotation * InHandAt, h.rotation * q);
    }

    // Its turn in its holder's hand, as the network has it (someone else's).
    internal bool TurnInHand(out Quaternion turn)
    {
        turn = Quaternion.identity;
        if (!Live || Object.HasStateAuthority || Holder == PlayerRef.None || InHand == 0)
        {
            return false;
        }
        NetworkApe ape = NetworkApe.Find(Holder);
        Transform h = ape != null ? (InHand == 2 ? ape.rightHand : ape.leftHand) : null;
        Quaternion q = InHandTurn;
        if (h == null || (q.x == 0f && q.y == 0f && q.z == 0f && q.w == 0f))
        {
            return false;
        }
        turn = h.rotation * q;
        return true;
    }

    private void Update()
    {
        if (wasLive && !Live)
        {
            Destroy(gameObject);
            return;
        }
        if (!Live || Object.HasStateAuthority)
        {
            return;
        }
        Asking();
        if (Time.unscaledTime < nextClaim)
        {
            return;
        }
        PlayerRef sa = Object.StateAuthority;
        if (sa == PlayerRef.None)
        {
            // no one's: the room's master takes it
            if (!Runner.IsSharedModeMasterClient)
            {
                return;
            }
            nextClaim = Time.unscaledTime + 1f;
            if (noneSince < 0f)
            {
                noneSince = Time.unscaledTime;
            }
            if (wantSince >= 0f)
            {
                return;
            }
            if (!Claims(PromisedElsewhere(), Time.unscaledTime - noneSince))
            {
                return;
            }
            Object.RequestStateAuthority();
        }
        else
        {
            if (!FreshDrop || item.Swallowed)
            {
                return;
            }
            nextClaim = Time.unscaledTime + 0.5f;
            if (GillaCaveSwitch.TakesOver(transform.position, sa))
            {
                Want(Why.Cave);
            }
        }
    }

    // ---- purchase numbers (a bought thing's number and buyer, kept by stashes and backpacks) ----

    public void SetProof(int number, string playFabId)
    {
        ProofNumber = number;
        ProofOf = playFabId ?? "";
    }

    public void SetPoured(NetworkId bag, int number, int kind)
    {
        PouredFrom = bag;
        PouredNumber = number;
        PouredKind = (byte)(kind >= 255 ? 255 : Mathf.Max(0, kind));
    }

    public bool PouredOutOf(NetworkId bag, out int number, out int kind)
    {
        number = 0;
        kind = -1;
        if (!Live || Gone || InAStash || PouredNumber < 1 || PouredFrom != bag)
        {
            return false;
        }
        number = PouredNumber;
        kind = PouredKind;
        return true;
    }

    public int ProofNumberNow
    {
        get { return Live ? ProofNumber : 0; }
    }

    public string ProofBuyerNow
    {
        get { return Live ? ProofOf.Value : ""; }
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        here.Remove(this);
        madeBy = Maker.None;
    }

    // ---- handing over (asked for by another headset) ----

    // Whether this headset lets it go to the asker.
    public static bool Gives(in Asked a)
    {
        if (!a.loose || a.busy || a.promised)
        {
            return false;
        }
        switch (a.why)
        {
            case Why.Grab:
                return a.askerHere;
            case Why.Spot:
                return a.askerMaster && a.onSpot;
            case Why.Cave:
                return a.freshDrop && a.askerHere && a.askerInCave;
            default:
                return false;
        }
    }

    public static Step Next(bool none, bool forOther, bool forMe, float noneFor, float wantedFor, float sinceAsk, int asked)
    {
        if ((forMe ? 8f : 3f) <= wantedFor)
        {
            return Step.GiveUp;
        }
        if (none)
        {
            return (noneFor < 3f && forOther) ? Step.Wait : Step.Request;
        }
        if (forMe)
        {
            return Step.Wait;
        }
        if (asked == 0)
        {
            return Step.Ask;
        }
        return (asked < 7 && sinceAsk >= 0.4f) ? Step.Ask : Step.Wait;
    }

    public static bool ReleaseDue(int ticksSincePromise, float looseFor)
    {
        return looseFor >= 0.25f && ticksSincePromise > 1;
    }

    public static bool Claims(bool forOther, float noneFor)
    {
        return (forOther ? 3f : 1f) <= noneFor;
    }

    public static bool TakenFromMe(bool heldHere, bool letGo, bool takerKnown)
    {
        return heldHere && !letGo && takerKnown;
    }

    public static bool TellsItem(bool mine, bool toSomeone, bool wantedHere)
    {
        return mine || toSomeone || !wantedHere;
    }

    // Lying loose here: in no hand, worn, bound, eaten, gone or stashed.
    private bool LooseHere()
    {
        if (item == null)
        {
            return false;
        }
        if (item.Hand >= 0 || item.Worn || item.Bound || item.Swallowed || item.Gone)
        {
            return false;
        }
        return !InAStash;
    }

    // A backpack still settling (things going into it or out of it).
    private bool Busy()
    {
        if (TryGetComponent(out GillaBackpack bag))
        {
            return bag.Settling;
        }
        return false;
    }

    private bool PromisedElsewhere()
    {
        PlayerRef to = GivenTo;
        if (to.RawEncoded < 1 || to == Runner.LocalPlayer)
        {
            return false;
        }
        return InRoom(Runner, to);
    }

    private static bool InRoom(NetworkRunner runner, PlayerRef p)
    {
        if (runner == null || p.RawEncoded < 1)
        {
            return false;
        }
        foreach (PlayerRef q in runner.ActivePlayers)
        {
            if (q == p)
            {
                return true;
            }
        }
        return false;
    }

    private void Want(Why why)
    {
        if (wantSince >= 0f && wantWhy == why)
        {
            return;
        }
        wantWhy = why;
        wantSince = Time.unscaledTime;
        asked = 0;
        Asking();
    }

    // Wanting it here: ask its holder for it, or take it when it's no one's; give up after a while.
    private void Asking()
    {
        if (wantSince < 0f)
        {
            return;
        }
        if (!Live || Object.HasStateAuthority)
        {
            wantSince = -1f;
            return;
        }
        bool off = item.Gone || item.Swallowed || InAStash;
        if (!off && wantWhy == Why.Grab && (HeldByOther || (item.Hand < 0 && !item.ThrowWaits)))
        {
            off = true;
        }
        if (!off && wantWhy == Why.Bag && HeldByOther)
        {
            off = true;
        }
        if (off)
        {
            if (wantWhy == Why.Grab)
            {
                if (item.Hand >= 0)
                {
                    GillaHands.Drop(item);
                }
                ClearThrowWait(item);
            }
            wantSince = -1f;
            return;
        }
        float now = Time.unscaledTime;
        PlayerRef sa = Object.StateAuthority;
        if (sa == PlayerRef.None && noneSince < 0f)
        {
            noneSince = now;
        }
        bool promised = PromisedElsewhere();
        PlayerRef given = GivenTo;
        PlayerRef me = Runner.LocalPlayer;
        float noneFor = sa == PlayerRef.None ? now - noneSince : 0f;
        if ((given == me ? 8f : 3f) <= now - wantSince)
        {
            Why why = wantWhy;
            float wantedFor = now - wantSince;
            wantSince = -1f;
            string whose = sa != PlayerRef.None ? "player " + sa.PlayerId.ToString() + "'s" : "no one's";
            string toYou = given == me ? ", promised to you" : "";
            if (why == Why.Grab)
            {
                Debug.Log(string.Format("[GillaItemNet] {0}: not handed over in {1:0.0} s ({2}{3}){4}", item.label, wantedFor, whose, toYou, ": out of your hand"));
                if (item.Hand >= 0)
                {
                    GillaHands.Drop(item);
                }
                ClearThrowWait(item);
            }
            else
            {
                Debug.Log(string.Format("[GillaItemNet] {0}: not handed over in {1:0.0} s ({2}{3}){4}", item.label, wantedFor, whose, toYou, ""));
                if (why == Why.Bag)
                {
                    bagAgainAt = now + 3f;
                }
            }
            return;
        }
        if (sa == PlayerRef.None)
        {
            if (promised && noneFor < 3f)
            {
                return;
            }
            if (now < nextRequest)
            {
                return;
            }
            nextRequest = now + 0.25f;
            Object.RequestStateAuthority();
            return;
        }
        if (given == me)
        {
            return;
        }
        if (asked != 0 && (now - askedAt < 0.4f || asked > 6))
        {
            return;
        }
        askedAt = now;
        asked++;
        RPC_Ask((byte)(wantWhy == Why.Bag ? Why.Grab : wantWhy));
    }

    // RECOVERY: unsure — the Rpc attribute's sources/targets aren't in the dump; asked of the state authority.
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Ask(byte kind, RpcInfo info = default)
    {
        if (info.IsInvokeLocal)
        {
            return;
        }
        if (!Live || !Object.HasStateAuthority || released)
        {
            return;
        }
        PlayerRef from = info.Source;
        if (from.RawEncoded < 1 || from == Runner.LocalPlayer)
        {
            return;
        }
        NetworkApe ape = NetworkApe.Find(from);
        bool apeHere = ape != null && ape.head != null;
        GillaItemDirector dir = GillaItemDirector.Instance;
        GillaCaveSwitch cave = GillaCaveSwitch.Instance;
        bool loose = LooseHere();
        bool busy = Busy();
        bool promised = givingTo != PlayerRef.None && givingTo != from;
        bool master = GillaRoomMaster.IsMaster(Runner, from);
        bool onSpot = dir != null && dir.OnSpot(transform.position);
        bool fresh = FreshDrop;
        bool inCave = fresh && cave != null && apeHere && cave.Inside(ape.head.position);
        Asked a = new Asked
        {
            why = (Why)kind,
            loose = loose,
            busy = busy,
            promised = promised,
            askerHere = apeHere,
            askerMaster = master,
            onSpot = onSpot,
            freshDrop = fresh,
            askerInCave = inCave
        };
        if (Gives(in a))
        {
            if (givingTo == from)
            {
                return;
            }
            givingTo = from;
            givenTick = (int)Runner.Tick;
            GivenTo = from;
            return;
        }
        float now = Time.unscaledTime;
        if (now < refusedToldAt)
        {
            return;
        }
        refusedToldAt = Time.unscaledTime + 5f;
        string why;
        if (!loose)
        {
            why = "it isn't lying loose here";
        }
        else if (busy)
        {
            why = "things are still going into it or out of it";
        }
        else if (promised)
        {
            why = "it's promised to someone else";
        }
        else if (kind == (byte)Why.Grab)
        {
            why = "their ape isn't here";
        }
        else
        {
            why = "not one to let go of for that";
        }
        // RECOVERY: unsure — {2} is the boxed ask kind; shown here as its Why name.
        Debug.Log(string.Format("[GillaItemNet] player {0} asked for {1} ({2}): not let go of ({3})", from.PlayerId, item.label, (Why)kind, why));
    }

    // Promised to someone: let go of once it's lain loose a moment (a quarter second) and two ticks have gone.
    private bool Give()
    {
        bool loose = LooseHere();
        if (!loose)
        {
            heldTick = (int)Runner.Tick;
        }
        if (givingTo == PlayerRef.None)
        {
            if (GivenTo != PlayerRef.None)
            {
                GivenTo = PlayerRef.None;
            }
            return false;
        }
        bool inRoom = InRoom(Runner, givingTo);
        bool busy = Busy();
        if (busy || !loose || !inRoom)
        {
            string why = !inRoom ? "they've left" : (!loose ? "taken up here first" : "things are still going into it or out of it");
            Debug.Log(string.Format("[GillaItemNet] {0}: not let go of to player {1} after all ({2})", item.label, givingTo.PlayerId, why));
            givingTo = PlayerRef.None;
            GivenTo = PlayerRef.None;
            return false;
        }
        bool settled = heldTick < 0 || ((int)Runner.Tick - heldTick) * Runner.DeltaTime >= 0.25f;
        int ticks = (int)Runner.Tick - givenTick;
        if (ticks < 2 || !settled)
        {
            return false;
        }
        released = true;
        releasedAt = Time.unscaledTime;
        Object.ReleaseStateAuthority();
        return true;
    }

    // Let go of but still this headset's after 3 s: kept here again.
    private bool ReleaseStuck()
    {
        float since = Time.unscaledTime - releasedAt;
        if (since < 3f)
        {
            return false;
        }
        Debug.LogWarning(string.Format("[GillaItemNet] {0}: let go of {1:0} s ago and still this headset's: moved here again", item.label, since));
        released = false;
        givingTo = PlayerRef.None;
        GivenTo = PlayerRef.None;
        return true;
    }

    // Taken from this headset while held here and never let go of: out of the hand.
    private void Taken()
    {
        float held = heldSince;
        heldSince = -1f;
        float rel = releasedAt;
        if (Runner == null)
        {
            return;
        }
        PlayerRef now = Object.StateAuthority;
        bool other = now.RawEncoded > 0 && now != Runner.LocalPlayer;
        if (!TakenFromMe(held >= 0f, rel >= 0f, other))
        {
            return;
        }
        if (item != null && item.Hand >= 0)
        {
            GillaHands.Drop(item);
        }
    }

    // ---- stand-ins for members the build calls that the project lacks ----

    // RECOVERY: stand-in for GillaRoomWord.CutOff(runner) (not in the project): the room's not running.
    private static bool RoomCutOff(NetworkRunner runner)
    {
        return runner == null || !runner.IsRunning;
    }

    private static readonly FieldInfo throwWaitsField = typeof(GillaItem).GetField("throwWaits", BindingFlags.Instance | BindingFlags.NonPublic);

    // RECOVERY: stand-in — the build clears GillaItem.throwWaits directly (private in the project).
    private static void ClearThrowWait(GillaItem thing)
    {
        if (throwWaitsField != null)
        {
            throwWaitsField.SetValue(thing, false);
        }
    }

}

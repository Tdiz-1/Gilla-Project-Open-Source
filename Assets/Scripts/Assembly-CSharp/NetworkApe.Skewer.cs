// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, cpp2il ISIL) -- not the original source.
// NetworkApe part: hooks and skewers (grapple hook, blades), release, finished.
using System;
using System.Collections;
using System.Collections.Generic;
using Fusion;
using Photon.Voice.Fusion;
using UnityEngine;

public partial class NetworkApe
{
	// How far (m) the eyes may sit from the hook/blade point, as the build clamps it.
	private const float SkEyesReach = 2.5f;
	// How fast a let-go throw may be (m/s).
	private const float SkReleaseSpeed = 16f;
	// Squared distance (m^2) a claimed let-go point may be from the head before the head is used instead.
	private const float SkReleaseFarSqr = 36f;

	// The copies of the tearing body (NetworkBootstrap's group), or null.
	private static Dismemberment[] SkCopies()
	{
		NetworkBootstrap boot = NetworkBootstrap.Instance;
		if (boot == null) return null;
		DismemberGroup group = boot.tearing;
		if (group == null) return null;
		return group.copies;
	}

	// Still a live networked object here.
	private bool SkLive()
	{
		if (this == null) return false;
		NetworkObject o = Object;
		if (o == null) return false;
		NetworkRunner r = o.Runner;
		if (r == null) return false;
		return r.Exists(o);
	}

	// ISIL line 9785
	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_Hook(PlayerRef holder, Vector3 eyesFromPoint, Quaternion hookTurn, Quaternion bodyTurn, float seen, RpcInfo info = default)
	{
		if (info.Source != holder) return;
		// RECOVERY: unsure -- the build calls Real twice (plus an inlined finite check); all three are checked here.
		if (!Real(eyesFromPoint) || !Real(hookTurn) || !Real(bodyTurn)) return;
		if (!Harms(holder))
		{
			HookRefused(holder, seen, "a hook", NoHarmWhy(holder));
			return;
		}
		if (!KillMove(holder, "Grapple"))
		{
			HookRefused(holder, seen, "a hook", "they aren't drawn as GRAPPLE here");
			return;
		}
		NetworkApe by = Find(holder);
		if (by == null) return;
		KillCam cam = KillCam.Local;
		if (cam == null) return;
		if (MonsterPlayer.IsMonster || GillaMapVote.OutOfHunt)
		{
			HookRefused(holder, seen, "a hook", "you're a monster, out of the hunt or not drawn yet");
			return;
		}
		GrappleHook hook = GrappleHook.Of(by);
		if (hook == null || !hook.Has || head == null)
		{
			HookRefused(holder, seen, "a hook", "no hook of theirs drawn here");
			return;
		}
		eyesFromPoint = Vector3.ClampMagnitude(eyesFromPoint, SkEyesReach);
		hookTurn = Quaternion.Normalize(hookTurn);
		bodyTurn = Quaternion.Normalize(bodyTurn);
		hookNamed = false;
		Transform point = hook.Hold(this, head.position);
		if (point != null && cam.BeginHeld(point, by.head, eyesFromPoint, hookTurn, bodyTurn))
		{
			Holder = holder;
			HolderRight = true;
			HolderEyes = eyesFromPoint;
			HolderTurn = hookTurn;
			HolderBody = bodyTurn;
			HolderBlade = 0;
			HolderBlade2 = 0;
			HolderHook = 1;
			NoteHolder();
			return;
		}
		hook.Release(this);
		HookRefused(holder, seen, "a hook", point == null ? "its hook here has no point" : "you can't be held now (" + cam.WhyNotHeld() + ")");
	}

	// ISIL line 10197
	public bool OnHolderHook(out Quaternion hookTurn, out Quaternion bodyTurn)
	{
		hookTurn = Quaternion.identity;
		bodyTurn = Quaternion.identity;
		if (!SkLive()) return false;
		if (Holder == PlayerRef.None) return false;
		if (HolderHook == 0) return false;
		if (!HolderRight) return false;
		if (!Real(HolderTurn) || !Real(HolderBody)) return false;
		GrappleHook hook = GrappleHook.Of(Find(Holder));
		if (hook == null) return false;
		if (!hook.Has) return false;
		hookTurn = Quaternion.Normalize(HolderTurn);
		bodyTurn = Quaternion.Normalize(HolderBody);
		return true;
	}

	// ISIL line 10259
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_HookGash(byte section, Vector3 entry, Vector3 way, float radius, float taper, float thick, float depth, RpcInfo info = default)
	{
		if (!DrillSane(section, 0, entry, way, ref radius, ref taper, ref thick, ref depth)) return;
		PlayerRef from = info.Source;
		if (!Harms(from)) return;
		if (!KillMove(from, "Grapple")) return;
		// the one who gashed already drew it on their own side
		if (Runner != null && from == Runner.LocalPlayer) return;
		way = way.normalized;
		NetworkApe by = Find(from);
		GrappleHook hook = GrappleHook.Of(by);
		GoreSection s = (GoreSection)section;
		GillaWounds shown = null;
		if (Object != null && Object.HasStateAuthority)
		{
			// the held one carves every copy of the tearing body; the copy that's showing is the one that bleeds
			// RECOVERY: unsure -- the build loops the copies and keeps the active one's wounds; first non-null kept if none is active.
			Dismemberment[] copies = SkCopies();
			if (copies != null)
			{
				for (int i = 0; i < copies.Length; i++)
				{
					Dismemberment copy = copies[i];
					if (copy == null) continue;
					GillaWounds w = AugerDrill.Carve(copy, s, 0, entry, way, radius, taper, depth, true, false, true);
					if (w == null) continue;
					if (shown == null || copy.gameObject.activeInHierarchy) shown = w;
				}
			}
		}
		else if (tearing != null)
		{
			shown = AugerDrill.Carve(tearing, s, 0, entry, way, radius, taper, depth, true, false, true);
		}
		if (shown != null)
		{
			if (hook != null) hook.Gashed(shown, s, entry, way);
			else shown.StabBlood(s, entry, way, true);
		}
		// RECOVERY: unsure -- sound placed at head + MiddleFromEyes (build adds the two; exact operands cut short).
		if (head != null) GrappleHook.StabSound(by, head.position + MiddleFromEyes);
	}

	// ISIL line 10635
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_HookProngs(int parts, Vector4 a0, Vector4 b0, Vector3 c0, Vector4 a1, Vector4 b1, Vector3 c1, Vector4 a2, Vector4 b2, Vector3 c2, Vector4 a3, Vector4 b3, Vector3 c3, RpcInfo info = default)
	{
		PlayerRef from = info.Source;
		if (!Harms(from)) return;
		if (!KillMove(from, "Grapple")) return;
		if (Runner != null && from == Runner.LocalPlayer) return;
		int n = MonsterPlayer.ProngsOf(parts, a0, b0, c0, a1, b1, c1, a2, b2, c2, a3, b3, c3, prongsTaken);
		if (n < 1) return;
		NetworkApe by = Find(from);
		GrappleHook hook = GrappleHook.Of(by);
		bool authority = Object != null && Object.HasStateAuthority;
		Dismemberment[] copies = authority ? SkCopies() : null;
		for (int k = 0; k < n && k < prongsTaken.Length; k++)
		{
			MonsterPlayer.ProngCut cut = prongsTaken[k];
			GillaWounds shown = null;
			if (authority)
			{
				// RECOVERY: unsure -- as RPC_HookGash: every copy cut, the active copy's wounds shown.
				if (copies != null)
				{
					for (int i = 0; i < copies.Length; i++)
					{
						Dismemberment copy = copies[i];
						if (copy == null) continue;
						GillaWounds w = GillaWounds.On(copy);
						if (w == null) continue;
						MonsterPlayer.ProngGash(w, cut.section, cut.entry, cut.way, cut.radius, cut.depth, cut.wide);
						if (shown == null || copy.gameObject.activeInHierarchy) shown = w;
					}
				}
			}
			else if (tearing != null)
			{
				shown = GillaWounds.On(tearing);
				if (shown != null) MonsterPlayer.ProngGash(shown, cut.section, cut.entry, cut.way, cut.radius, cut.depth, cut.wide);
			}
			if (shown == null) continue;
			if (hook != null) hook.ProngGashed(shown, cut.section, cut.entry, cut.way, cut.comesOut);
			else shown.StabBlood(cut.section, cut.entry, cut.way, cut.comesOut);
		}
	}

	// ISIL line 11094
	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_HookKill(NetworkBool reels, float seen, RpcInfo info = default)
	{
		PlayerRef from = info.Source;
		if (IsMonster)
		{
			NotTaken(Find(from), seen);
			return;
		}
		if (!Harms(from))
		{
			HookRefused(from, seen, "a head kill", NoHarmWhy(from));
			return;
		}
		if (!KillMove(from, "Grapple"))
		{
			HookRefused(from, seen, "a head kill", "they aren't drawn as GRAPPLE here");
			return;
		}
		NetworkApe by = Find(from);
		if (by == null) return;
		if (KillCam.Local == null) return;
		if (MonsterPlayer.IsMonster || GillaMapVote.OutOfHunt)
		{
			HookRefused(from, seen, "a head kill", "you're a monster, out of the hunt or not drawn yet");
			return;
		}
		GrappleHook hook = GrappleHook.Of(by);
		if (hook != null && head != null && hook.OnIt)
		{
			if (reels) hook.AwaitBody(head.position, 1.5f, false);
			else hook.Bounce(head.position, true);
		}
		RPC_HookKilled(from, reels);
		// <>c.<RPC_HookKill>b__675_0
		GillaWounds.ThenAll(() =>
		{
			KillCam cam = KillCam.Local;
			if (cam != null) cam.Die(false);
		});
	}

	// ISIL line 11454
	[Rpc(RpcSources.StateAuthority, RpcTargets.All)]
	public void RPC_HookKilled(PlayerRef by, NetworkBool reels, RpcInfo info = default)
	{
		// the held one already did all this as it sent it
		if (Object != null && Object.HasStateAuthority) return;
		if (IsMonster) return;
		if (!FromOwner(info)) return;
		if (!Harms(by)) return;
		if (!KillMove(by, "Grapple")) return;
		if (!(Runner != null && Runner.LocalPlayer == by))
		{
			GrappleHook hook = GrappleHook.Of(Find(by));
			if (hook != null && head != null && hook.OnIt)
			{
				if (reels) hook.AwaitBody(head.position, 1.5f, false);
				else hook.Bounce(head.position, true);
			}
		}
		// <RPC_HookKilled>b__676_0
		GillaWounds.ThenAll(() =>
		{
			if (!SkLive()) return;
			DeadHere(Vector3.zero);
		});
	}

	// ISIL line 11735
	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_Skewer(PlayerRef holder, NetworkBool rightHand, Vector3 eyesFromPoint, byte along, byte thick, Quaternion bladeTurn, Quaternion bodyTurn, float seen, RpcInfo info = default)
	{
		if (along == 0) return;
		if (info.Source != holder) return;
		// RECOVERY: unsure -- the build calls Real twice (plus an inlined finite check); all three are checked here.
		if (!Real(eyesFromPoint) || !Real(bladeTurn) || !Real(bodyTurn)) return;
		if (!Harms(holder)) return;
		if (!KillMove(holder, "Skewer")) return;
		NetworkApe by = Find(holder);
		if (by == null) return;
		KillCam cam = KillCam.Local;
		if (cam == null) return;
		// RECOVERY: unsure -- the monster/out-of-hunt, not-fresh and couldn't-hold paths all reach the one
		// NotTaken(Find(holder), seen) tail; which of them return quietly instead is cut short.
		if (MonsterPlayer.IsMonster || GillaMapVote.OutOfHunt)
		{
			NotTaken(by, seen);
			return;
		}
		SkewerBlades blades = SkewerBlades.Of(by);
		if (blades == null) return;
		bool right = rightHand;
		if (!blades.Has(right)) return;
		eyesFromPoint = Vector3.ClampMagnitude(eyesFromPoint, SkEyesReach);
		float a = Mathf.Clamp((along - 1) / 254f, 0.2f, 1f);
		float t = thick / 200f;
		blades.SetAlong(right, this, a, t);
		bladeTurn = Quaternion.Normalize(bladeTurn);
		bodyTurn = Quaternion.Normalize(bodyTurn);
		Transform point = blades.Point(right, this);
		if (cam.BeginHeld(point, by.head, eyesFromPoint, bladeTurn, bodyTurn))
		{
			Holder = holder;
			HolderRight = rightHand;
			HolderEyes = eyesFromPoint;
			HolderBlade = BladeByte(a);
			HolderTurn = bladeTurn;
			HolderBody = bodyTurn;
			HolderBlade2 = 0;
			HolderThick = thick;
			HolderHook = 0;
			skewerRide.Begin(a, t);
			NoteHolder();
			return;
		}
		NotTaken(Find(holder), seen);
	}

	// ISIL line 12123
	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_Skewer2(PlayerRef holder, NetworkBool rightHand, Vector3 eyesFromPoint, byte along, byte thick, Quaternion bladeTurn, RpcInfo info = default)
	{
		if (info.Source != holder) return;
		if (Holder != holder) return;
		if (HolderBlade == 0) return;
		bool right = rightHand;
		bool first = HolderRight;
		// the second blade has to be the other hand's
		if (right == first) return;
		if (along == 0) return;
		// RECOVERY: unsure -- one Real call in the build (plus an inlined finite check); both checked here.
		if (!Real(eyesFromPoint) || !Real(bladeTurn)) return;
		if (!Harms(holder)) return;
		if (!KillMove(holder, "Skewer")) return;
		NetworkApe by = Find(holder);
		if (by == null) return;
		KillCam cam = KillCam.Local;
		if (cam == null) return;
		if (cam.HeldBy == null) return;
		if (MonsterPlayer.IsMonster) return;
		SkewerBlades blades = SkewerBlades.Of(by);
		if (blades == null) return;
		if (!blades.Has(right)) return;
		if (!blades.Has(first)) return;
		// still on the first blade
		if (cam.HeldBy != blades.Point(first, this)) return;
		eyesFromPoint = Vector3.ClampMagnitude(eyesFromPoint, SkEyesReach);
		float a = Mathf.Clamp((along - 1) / 254f, 0.2f, 1f);
		float t = thick / 200f;
		blades.SetAlong(right, this, a, t);
		bladeTurn = Quaternion.Normalize(bladeTurn);
		cam.AddBlade(blades.Point(right, this), eyesFromPoint, bladeTurn);
		HolderBlade2 = BladeByte(a);
		HolderEyes2 = eyesFromPoint;
		HolderTurn2 = bladeTurn;
		skewerRide2.Begin(a, t);
	}

	// ISIL line 12497
	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_SkewerOut(NetworkBool rightHand, RpcInfo info = default)
	{
		if (Holder == PlayerRef.None) return;
		if (info.Source != Holder) return;
		if (HolderBlade == 0) return;
		if (HolderBlade2 == 0) return;
		bool right = rightHand;
		bool first = HolderRight;
		BladeOut(right == first);
	}

	// ISIL line 12669
	// One of two blades comes out: first = the first blade (the second one takes over), else the second.
	private void BladeOut(bool first)
	{
		KillCam cam = KillCam.Local;
		if (first)
		{
			HolderRight = !HolderRight;
			HolderBlade = HolderBlade2;
			HolderEyes = HolderEyes2;
			HolderTurn = HolderTurn2;
			skewerRide = skewerRide2;
			if (cam != null) cam.TakeSecondBlade();
		}
		else
		{
			if (cam != null) cam.DropSecondBlade();
		}
		HolderBlade2 = 0;
	}

	// ISIL line 12728
	[Rpc(RpcSources.All, RpcTargets.All)]
	public void RPC_SkewerStab(byte section, Vector3 point, Vector3 way, Vector3 wide, byte outSection, Vector3 outPoint, Vector3 outWay, byte thick, RpcInfo info = default)
	{
		if (section > 3) return;
		if (!OnBody(section, point)) return;
		if (!Real(point) || !Real(way)) return;
		PlayerRef from = info.Source;
		if (!Harms(from)) return;
		if (!KillMove(from, "Skewer")) return;
		// it came out the other side too
		// RECOVERY: unsure -- the build checks outSection <= 3, OnBody(outSection, ..) and an inlined finite check;
		// the finite check is read here as outWay and the OnBody point as outPoint.
		bool comesOut = outSection <= 3 && OnBody(outSection, outPoint) && Real(outWay);
		way = Vector3.ClampMagnitude(way, 1f);
		wide = Vector3.ClampMagnitude(wide, 1f);
		outWay = Vector3.ClampMagnitude(outWay, 1f);
		float after = GillaWounds.ThroughAfter(thick / 200f);
		GoreSection s = (GoreSection)section;
		GoreSection o = (GoreSection)outSection;
		if (Object != null && Object.HasStateAuthority)
		{
			Dismemberment[] copies = SkCopies();
			if (copies != null)
			{
				for (int i = 0; i < copies.Length; i++)
				{
					Dismemberment copy = copies[i];
					if (copy == null) continue;
					GillaWounds w = GillaWounds.On(copy);
					if (w != null) w.Stabbed(s, point, way, wide, comesOut, o, outPoint, outWay, after);
				}
			}
			Record(s, point, 0.017f, true);
			if (comesOut) Record(o, outPoint, 0.017f, true);
		}
		else if (tearing != null)
		{
			GillaWounds w = GillaWounds.On(tearing);
			if (w != null) w.Stabbed(s, point, way, wide, comesOut, o, outPoint, outWay, after);
		}
		if (head != null) SkewerBlades.StabSound(Find(from), head.position + MiddleFromEyes);
	}

	// ISIL line 13142
	// Held on the hook: keep the view on the hook's point (or where the hook left you), and keep you on it.
	private void HookHang()
	{
		if (Holder == PlayerRef.None) return;
		if (HolderHook == 0) return;
		if (head == null) return;
		KillCam cam = KillCam.Local;
		NetworkApe by = Find(Holder);
		GrappleHook hook = GrappleHook.Of(by);
		if (cam == null) return;
		if (hook == null) return;
		if (cam.HeldBy == null) return;
		bool notLeft = hookLeft == null || cam.HeldBy != hookLeft;
		// held by something else now
		if (cam.HeldBy != hook.Point && notLeft) return;
		if (OnHookByWord(by))
		{
			if (!notLeft) cam.HeldOn(hook.Point);
			Transform point = hook.Hold(this, head.position - HolderEyes);
			if (point != null) KeepHookLeft(point);
			return;
		}
		if (!hookLeftKept) return;
		Transform left = LeftOnHook();
		if (notLeft) cam.HeldOn(left);
	}

	// ISIL line 13288
	// On a blade (or two): slide along it by its push, weight and grip; off the tip lets go of that blade.
	private void SkewerSlide(float dt)
	{
		if (Holder == PlayerRef.None) return;
		if (HolderBlade == 0) return;
		KillCam cam = KillCam.Local;
		NetworkApe by = Find(Holder);
		SkewerBlades blades = SkewerBlades.Of(by);
		if (cam == null) return;
		if (cam.HeldBy == null) return;
		if (blades == null) return;
		if (!blades.Has(HolderRight)) return;
		if (cam.HeldBy != blades.Point(HolderRight, this)) return;
		bool right = HolderRight;
		float lo, hi;
		blades.Room(right, this, skewerRide.along, skewerRide.thick, skewerRide.Pushing, out lo, out hi);
		Vector3 root = blades.Root(right);
		Vector3 tip = blades.Tip(right);
		float length = blades.FullLength(right);
		float a = skewerRide.Step(root, tip, length, dt, lo, hi, HolderBlade2 != 0);
		if (HolderBlade2 != 0 && blades.Has(!right))
		{
			bool other = !right;
			float lo2, hi2;
			blades.Room(other, this, skewerRide2.along, skewerRide2.thick, skewerRide2.Pushing, out lo2, out hi2);
			float a2 = skewerRide2.Step(blades.Root(other), blades.Tip(other), blades.FullLength(other), dt, lo2, hi2, true);
			if (skewerRide2.Off)
			{
				blades.OffSound(blades.Tip(other), blades.Way(other));
				BladeOut(false);
			}
			else
			{
				blades.SetAlong(other, this, a2, skewerRide2.thick);
				HolderBlade2 = BladeByte(a2);
			}
		}
		if (skewerRide.Off)
		{
			Vector3 way = blades.Way(right);
			blades.OffSound(blades.Tip(right), way);
			if (HolderBlade2 != 0)
			{
				BladeOut(true);
				return;
			}
			cam.EndHeld(way * Mathf.Max(skewerRide.going, 0.5f));
			HolderBlade = 0;
			return;
		}
		blades.SetAlong(right, this, a, skewerRide.thick);
		HolderBlade = BladeByte(a);
	}

	// ISIL line 13504
	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_Release(Vector3 at, Vector3 velocity, RpcInfo info = default)
	{
		if (!Real(at) || !Real(velocity)) return;
		if (!Holds(info.Source)) return;
		// a let-go claimed far from the head lets go at the head
		if (head != null && (at - head.position).sqrMagnitude > SkReleaseFarSqr) at = head.position;
		if (HolderHook != 0)
		{
			GrappleHook hook = GrappleHook.Of(Find(Holder));
			if (hook != null) hook.Release(this);
		}
		KillCam cam = KillCam.Local;
		if (cam == null) return;
		if (cam.HeldBy == null) return;
		cam.EndHeld(at, Vector3.ClampMagnitude(velocity, SkReleaseSpeed));
	}

	// ISIL line 13775
	[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
	public void RPC_Finished(RpcInfo info = default)
	{
		if (!Holds(info.Source)) return;
		KillCam cam = KillCam.Local;
		if (cam == null) return;
		if (MonsterPlayer.IsMonster) return;
		cam.Finished();
	}
}

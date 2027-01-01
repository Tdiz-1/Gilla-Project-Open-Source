// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (MonsterAnimEvents.c.txt / raw ARM64), not the original source.
// A monster model's animation events: its footsteps (or, played on its arms, its hands' stomps), and the
// sounds, haptics and kill-cam cues of its kill and pry clips.
using System;
using UnityEngine;
using UnityEngine.XR;
using Random = UnityEngine.Random;
using Object = UnityEngine.Object;

public class MonsterAnimEvents : MonoBehaviour
{
	public MonsterBrain brain;
	public AudioClip[] footsteps;
	// What a held hammer's hand stomps with (when set), instead of the footsteps: set on the monster (the
	// newer build's Crush has its own), or at runtime by a hammer.
	public AudioClip[] hammerSteps;
	[Range(0, 1)]
	public float footstepVolume = 1f;
	[Tooltip("Bigger monsters stomp lower: 1 = as recorded.")]
	public float footstepPitch = 1f;
	[Tooltip("Each step's pitch is picked between these (times Footstep Pitch), never near the last step's, so every step sounds a little different, as your own hands' do (HandFeedback: 0.88 to 1.12).")]
	public float stepPitchLow = 0.92f;
	[Tooltip("Each step's pitch is picked between these (times Footstep Pitch), never near the last step's, so every step sounds a little different, as your own hands' do (HandFeedback: 0.88 to 1.12).")]
	public float stepPitchHigh = 1.06f;
	[Tooltip("How far its footsteps carry (m): full within a couple of metres, about a third by 8 m, a faint thud out near here - and the further off, the more of what reaches you is the building's echo.")]
	public float footstepRange = 45f;
	public AudioClip[] grabSounds;
	[Tooltip("Its jumpscare: screamed in your face the moment it grabs you (KillGrab), loud (Skull3: the user's screams.mp3).")]
	public AudioClip[] jumpscareSounds;
	public float jumpscareVolume = 1f;
	[Tooltip("Its kill has its own cue for the scream (KillScream), later than the grab: Skull3 screams as he holds you up to his face, through the stab and the bite.")]
	public bool screamOnCue;
	public AudioClip[] biteSounds;
	[Tooltip("Claws through your chest (KillStab).")]
	public AudioClip[] stabSounds;
	[Tooltip("You hitting the floor: thrown, or knocked over (KillLand).")]
	public AudioClip[] landSounds;
	[Tooltip("Its claws digging in at a hazard door's foot (the Pry clip's PryScrape).")]
	public AudioClip[] clawSounds;
	[Tooltip("Its palms slamming a shut hazard door before it pries it (the Pry clip's PryBang).")]
	public AudioClip[] bangSounds;
	[Tooltip("Your arm torn off in its kill (KillTear: Gullet grinds your right arm off before it eats you).")]
	public AudioClip[] tearSounds;
	// Runtime only (MonsterAvatar sets it for a monster played on its arms): its steps are its hands
	// coming down (Stomp), not its animation's footstep events.
	[NonSerialized]
	public bool stepsByHand;
	private float lastStep;
	private float lastStepPitch;
	private static AnimationCurve farFall;
	private static AnimationCurve farWet;
	private static AudioListener ears;
	private const int Walls = -5893;

	// Whether this monster's kill is the one you're in.
	private bool KillingYou
	{
		get
		{
			if (brain == null) return false;
			KillCam cam = KillCam.Local;
			if (cam == null) return false;
			if (!cam.Busy) return false;
			return cam.Killer == brain;
		}
	}

	public void Footstep(AnimationEvent e)
	{
		if (stepsByHand) return;
		if (e != null)
		{
			if (e.animatorClipInfo.clip != null && e.animatorClipInfo.weight < 0.5f) return;
		}
		Vector3 at = transform.position;
		float volume = footstepVolume;
		float loud = 1f;
		if (brain != null && brain.Hurt != null)
		{
			loud = brain.Hurt.StepLoud();
		}
		Step(at, volume * loud);
	}

	// A hand of a monster played on its arms coming down on the floor (MonsterAvatar), as hard as hard
	// (0..1): its step. The right hand thuds with hammerSteps when it has them.
	public void Stomp(Vector3 at, float hard, bool rightHand = false)
	{
		float scale;
		if (hard < 0f)
		{
			scale = 0.6f;
		}
		else if (hard > 1f)
		{
			scale = 1f;
		}
		else
		{
			scale = hard * 0.4f + 0.6f;
		}
		AudioClip[] clips = null;
		if (rightHand && hammerSteps != null && hammerSteps.Length != 0) clips = hammerSteps;
		Step(at, footstepVolume * scale, clips);
	}

	// A step at `at` (clips: its footsteps when not given), carrying out to footstepRange, muffled through walls.
	private void Step(Vector3 at, float volume, AudioClip[] clips = null)
	{
		if (ears == null) ears = Object.FindAnyObjectByType<AudioListener>();
		if (ears != null)
		{
			if (ShopRooms.Holds(ears.transform.position)) return;
		}
		if (ears != null)
		{
			// a hazard door shut between you and it: you don't hear it
			if (MonsterDread.ShutOut(ears.transform.position, at)) return;
		}
		if (Time.time - lastStep < 0.08f) return;
		lastStep = Time.time;
		// a pitch between stepPitchLow and stepPitchHigh, not too near the last step's
		float apart = (stepPitchHigh - stepPitchLow) * 0.3f;
		float pick = Random.Range(stepPitchLow, stepPitchHigh);
		for (int tries = 6; tries > 0 && Mathf.Abs(pick - lastStepPitch) < apart; tries--)
		{
			pick = Random.Range(stepPitchLow, stepPitchHigh);
		}
		if (Mathf.Abs(pick - lastStepPitch) < apart)
		{
			if (lastStepPitch + apart > stepPitchHigh)
			{
				pick = Random.Range(stepPitchLow, lastStepPitch - apart);
			}
			else if (lastStepPitch - apart < stepPitchLow)
			{
				pick = Random.Range(lastStepPitch + apart, stepPitchHigh);
			}
			else if (Random.value >= 0.5f)
			{
				pick = Random.Range(stepPitchLow, lastStepPitch - apart);
			}
			else
			{
				pick = Random.Range(lastStepPitch + apart, stepPitchHigh);
			}
		}
		lastStepPitch = pick;
		if (clips == null) clips = footsteps;
		AudioSource src = Play(clips, volume, pick * footstepPitch, 1f);
		if (src == null) return;
		src.transform.position = at;
		if (farFall == null)
		{
			farFall = new AnimationCurve(new Keyframe[]
			{
				new Keyframe(0f, 1f),
				new Keyframe(0.035f, 1f),
				new Keyframe(0.18f, 0.35f),
				new Keyframe(0.45f, 0.12f),
				new Keyframe(0.78f, 0.04f),
				new Keyframe(1f, 0f)
			});
		}
		if (farWet == null)
		{
			farWet = new AnimationCurve(new Keyframe[]
			{
				new Keyframe(0f, 1f),
				new Keyframe(0.25f, 1.1f),
				new Keyframe(1f, 1.1f)
			});
		}
		src.rolloffMode = AudioRolloffMode.Custom;
		src.maxDistance = footstepRange;
		src.SetCustomCurve(AudioSourceCurveType.CustomRolloff, farFall);
		src.SetCustomCurve(AudioSourceCurveType.ReverbZoneMix, farWet);
		src.priority = 64;
		if (Muffled(src.transform.position + Vector3.up * 0.3f))
		{
			AudioLowPassFilter lp = src.gameObject.AddComponent<AudioLowPassFilter>();
			lp.cutoffFrequency = 500f;
			src.volume = src.volume * 0.8f;
		}
	}

	// A wall between you and at (either way, not the monster's own colliders).
	private bool Muffled(Vector3 at)
	{
		RaycastHit hit;
		if (ears == null) ears = Object.FindAnyObjectByType<AudioListener>();
		if (ears == null) return false;
		Vector3 start = ears.transform.position;
		Transform self = brain != null ? brain.transform : transform;
		if (Physics.Linecast(start, at, out hit, -5893, QueryTriggerInteraction.Ignore))
		{
			if (!hit.collider.transform.IsChildOf(self)) return true;
		}
		if (!Physics.Linecast(at, start, out hit, -5893, QueryTriggerInteraction.Ignore)) return false;
		return !hit.collider.transform.IsChildOf(self);
	}

	public void KillGrab()
	{
		Play(grabSounds, 1f, Random.Range(0.95f, 1.05f), 6f);
		if (screamOnCue) return;
		KillScream();
	}

	public void KillScream()
	{
		if (!KillingYou) return;
		AudioSource src = Play(jumpscareSounds, jumpscareVolume * 0.5f, 1f, 10f);
		if (src != null)
		{
			src.spatialBlend = 0f;
		}
	}

	public void KillBite()
	{
		Play(biteSounds, 1f, Random.Range(0.9f, 1.05f), 6f);
		if (brain != null)
		{
			brain.OnBite();
		}
	}

	public void KillBlink()
	{
		Play(footsteps, footstepVolume, footstepPitch * Random.Range(0.74f, 0.84f), 8f);
		if (KillingYou)
		{
			KillCam.Local.Blink(0.13f);
		}
	}

	public void KillGrind()
	{
		Play(footsteps, footstepVolume * 0.55f, footstepPitch * Random.Range(0.5f, 0.6f), 6f);
	}

	public void KillTwist()
	{
		Play(grabSounds, 1f, Random.Range(0.62f, 0.72f), 6f);
		if (KillingYou)
		{
			KillCam.Local.Twist(95f, 0.13f);
		}
	}

	public void KillNip()
	{
		Play(biteSounds, 0.8f, Random.Range(1.05f, 1.2f), 6f);
		Buzz(XRNode.LeftHand, 0.75f, 0.1f);
		Buzz(XRNode.RightHand, 0.75f, 0.1f);
	}

	public void KillStab()
	{
		Play(stabSounds, 1f, Random.Range(0.7f, 0.8f), 6f);
		Buzz(XRNode.LeftHand, 0.9f, 0.25f);
		Buzz(XRNode.RightHand, 0.9f, 0.25f);
		if (brain != null)
		{
			brain.OnStab();
		}
	}

	public void KillTear()
	{
		Play(tearSounds, 1f, Random.Range(0.85f, 0.95f), 6f);
		Buzz(XRNode.RightHand, 1f, 0.4f);
		if (brain != null)
		{
			brain.OnTear();
		}
	}

	// You dropped into water by it: a splash where its face is (its own, without a brain), unless that's
	// well under a pool's surface.
	public void KillSplash()
	{
		Transform from = brain != null && brain.face != null ? brain.face : transform;
		Vector3 at = from.position;
		GillaSplashPool pool = GillaSplashPool.At(at);
		if (pool == null || at.y > pool.Surface - 1f)
		{
			GillaSplashDirector.Show(at, 1f, true);
		}
		if (brain == null) return;
		if (!KillingYou) return;
		Buzz(XRNode.LeftHand, 0.6f, 0.15f);
		Buzz(XRNode.RightHand, 0.6f, 0.15f);
	}

	public void KillThrow()
	{
		Buzz(XRNode.LeftHand, 0.4f, 0.12f);
		Buzz(XRNode.RightHand, 0.4f, 0.12f);
		if (brain != null)
		{
			brain.OnThrow();
		}
	}

	public void KillLand()
	{
		Play(landSounds, 1f, Random.Range(0.85f, 0.95f), 6f);
		Buzz(XRNode.LeftHand, 0.7f, 0.15f);
		Buzz(XRNode.RightHand, 0.7f, 0.15f);
	}

	public void PryScrape()
	{
		Play(clawSounds, 1f, Random.Range(0.95f, 1.05f), 6f);
	}

	public void PryBang()
	{
		Play(bangSounds, 1f, Random.Range(0.92f, 1.04f), 15f);
	}

	// One of clips, played where the monster is (a 3D sound out to range * 3), if it's on your side.
	private AudioSource Play(AudioClip[] clips, float volume, float pitch, float range)
	{
		if (clips == null || clips.Length == 0) return null;
		if (!GillaBackroomsSwitch.OnYourSide(transform.position)) return null;
		AudioClip clip = clips[Random.Range(0, clips.Length)];
		if (clip == null) return null;
		GameObject obj = new GameObject("MonsterSfx_" + clip.name);
		obj.transform.position = transform.position;
		AudioSource src = obj.AddComponent<AudioSource>();
		src.clip = clip;
		GillaAudioVolume.Route(src, GillaAudioVolume.Kind.Sfx);
		src.volume = volume;
		src.pitch = pitch;
		src.spatialBlend = 1f;
		src.minDistance = range;
		src.maxDistance = range * 3f;
		src.rolloffMode = AudioRolloffMode.Linear;
		src.dopplerLevel = 0f;
		src.Play();
		Object.Destroy(obj, clip.length / Mathf.Max(pitch, 0.1f) + 0.1f);
		return src;
	}

	// The controller's haptics, only when it's your kill.
	private void Buzz(XRNode node, float amp, float seconds)
	{
		if (!KillingYou) return;
		InputDevice device = InputDevices.GetDeviceAtXRNode(node);
		if (device.isValid)
		{
			device.SendHapticImpulse(0, Mathf.Clamp01(amp), seconds);
		}
	}
}

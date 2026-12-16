// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// A monster on its legs plants its feet (the newer build's): standing still on uneven ground (a stair,
// a slope, a rock) each foot goes onto the ground under it, not onto the flat floor its body stands on.
// The body comes down as far as the lower foot's ground and the other leg folds up onto its own (Stance,
// with Fold's two-bone reach). Walking, its moves have the feet: how still its clip has them (PlantOf)
// lets the planting in and out, and up in the air there's none.
using UnityEngine;

public partial class MonsterAvatar
{
    // How planted its feet are (0 where its moves put them, 1 on the ground under them), eased.
    private float plantAt;

    // A foot reaches this far up or down to the ground under it (of its eye height).
    private const float PlantReach = 0.35f;
    // How fast the planting comes in or goes (all the way, per second).
    private const float PlantRate = 3f;

    // Standing still with its feet planted.
    public bool StandsInIdle
    {
        get { return plantAt > 0.5f; }
    }

    // How still its clip has its feet (1 standing, 0 walking): its idle has Speed or Pace (your own's
    // walk goes by Pace) at nothing.
    private static float PlantOf(Animator anim)
    {
        if (anim == null || !anim.isActiveAndEnabled) return 0f;
        float moving = Mathf.Min(anim.GetFloat(SpeedId), anim.GetFloat(PaceId));
        return Mathf.Clamp01(1f - moving / 0.3f);
    }

    // Each foot onto the ground under it (no more than gap up or down, m) from the floor it stands on
    // (floorY, world height): the body down for the lower one, the other folded up onto its own.
    private void Stance(float gap, float floorY, float dt)
    {
        bool can = entry != null && entry.legs && !entry.hangs && !entry.onArms && footL != null && footR != null && onHead < 0.05f;
        plantAt = Mathf.MoveTowards(plantAt, can ? PlantOf(anim) : 0f, dt * PlantRate);
        if (plantAt <= 0.01f || gap <= 0.001f) return;
        float upL = GroundUnder(footL.position, floorY, gap) * plantAt;
        float upR = GroundUnder(footR.position, floorY, gap) * plantAt;
        float low = Mathf.Min(0f, Mathf.Min(upL, upR));
        if (low < 0f)
        {
            transform.position += Vector3.up * low;
        }
        Fold(thighL, shinL, footL, footL.position.y + (upL - low));
        Fold(thighR, shinR, footR, footR.position.y + (upR - low));
    }

    // How much higher (or lower: under 0) the ground under a foot is than the floor (m, within gap).
    private static float GroundUnder(Vector3 foot, float floorY, float gap)
    {
        RaycastHit hit;
        Vector3 from = new Vector3(foot.x, floorY + gap, foot.z);
        if (!Physics.Raycast(from, Vector3.down, out hit, gap * 2f, Floor, QueryTriggerInteraction.Ignore)) return 0f;
        return Mathf.Clamp(hit.point.y - floorY, -gap, gap);
    }
}

// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (cpp2il ISIL); earlier updated to the newer build's
// catalog (Rot and Crush; Paragon and the Hoagie were taken out, not being in the original game; and every entry's forearmRoll and handScale, now in the asset).
using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Gilla/Monster Catalog")]
public class MonsterCatalog : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public string name;
        [Tooltip("Its button on the stands.")]
        public string label;
        public GameObject prefab;
        [Tooltip("Its eyes' height standing, at the size it's played (m): a monster player's view is put here.")]
        public float eyeHeight = 1.6f;
        [Tooltip("How far it reaches from its shoulder, at the size it's played (m).")]
        public float reach;
        public float walkSpeed;
        public float runSpeed;
        [Tooltip("Played by a player: moves on the thumbstick (it has legs) - else it crawls on its arms, the ape's way, at its size.")]
        public bool legs;
        [Tooltip("Played by a player: picks players up (and tears them apart) - else it kills with a touch.")]
        public bool grabs;
        [Tooltip("Its body without its head, neck, jaw and eyes, for the player wearing it: their eyes are in its head (baked by Build Monster Prefabs - an imported mesh can't be cut at runtime on the Quest).")]
        public Mesh firstPersonMesh;
        [Tooltip("Which way each palm faces, in its hand bone's own space (left, right): its fingers curl toward it, and a player's hands turn the monster's to their controllers by it.")]
        public Vector3 palmL;
        [Tooltip("Which way each palm faces, in its hand bone's own space (left, right): its fingers curl toward it, and a player's hands turn the monster's to their controllers by it.")]
        public Vector3 palmR;
        [Tooltip("Its body is held up by its arms alone (legless, nothing else on the floor: the Grinner). Played, you're sized to its arms, not its eyes, so its hands reach yours, and its body hangs from your head, its eyes on yours as you crouch or rise.")]
        public bool hangs;
        [Tooltip("Played by a player: it goes on its arms and its arms are always theirs. It never walks or gallops by itself, and its stomps are their hands coming down on the floor, not its animation's.")]
        public bool onArms;
        [Tooltip("Its size played by a player, against the one that hunts you, which stays as it is (the user, 2026-11-03: \"can you make the grinner smaller when you're the monster?\"). eyeHeight and reach are at this size.")]
        public float playedSize = 1f;
        [Tooltip("On GILLA-LAB's MONSTERS tab, to pick as the one you are when you're BE THE MONSTER's monster (MonsterChoice; the user, 2026-11-13: \"make a new section on gilla lab called monsters and show the different monster models you can play as as if they were a cosmetic\").")]
        public bool choosable;
        [Tooltip("Played, its elbows are a true hinge (MonsterAvatar.HingeReach): its forearm only ever turns against its upper arm about the elbow's own hinge, never twisting or bending sideways there (the robot, its forearm's elbow block one, and the Pickaxe; the user, 2026-11-14: \"make sure elbow bends at elbow\", and of the rest, \"the grinner is fine so only whatever other monster needs it\").")]
        public bool hingeArms;
        [Tooltip("Played, its forearm takes all of its hand's roll about the arm, its wrist none (Crush, his hammer in his fist): else the wrist and the forearm share it.")]
        public bool forearmRoll;
        [Tooltip("Its hands' size played, against the rest of it (Rot: 0.852); 1 as they're modelled.")]
        public float handScale = 1f;
        // How far the fingers and thumb curl when played (left, right); 0 means Poser's usual 80 / 50.
        public float fingerCurlL;
        public float thumbCurlL;
        public float fingerCurlR;
        public float thumbCurlR;

        // Whether its forearm carries all of the hand's roll when played: set so (forearmRoll), or a true
        // hinge elbow (hingeArms: the Robot, the Pickaxe), which can't twist, so its forearm has to.
        // RECOVERY: kept for project callers (not in build)
        public bool RollsForearm
        {
            get { return forearmRoll || hingeArms; }
        }

        // Its hands' size, sane (handScale; 1 when it's unset or nonsense).
        // RECOVERY: kept for project callers (not in build)
        public float HandScale
        {
            get { return handScale > 0.05f && !float.IsNaN(handScale) ? Mathf.Clamp(handScale, 0.25f, 4f) : 1f; }
        }
    }

    public Entry[] monsters = new Entry[0];
    private static MonsterCatalog loaded;

    public static MonsterCatalog Get()
    {
        if (loaded == null)
        {
            loaded = GillaContent.ScaleFogGroup<MonsterCatalog>("MonsterCatalog");
        }
        return loaded;
    }

    // A monster's number (its index + 1, as MonsterPlayer.Current) by its catalog name; 0 if there's none.
    // RECOVERY: kept for project callers (not in build; the build's is MonsterChoice.NumberOf)
    public static int NumberOf(string name)
    {
        MonsterCatalog catalog = Get();
        if (catalog == null || catalog.monsters == null || string.IsNullOrEmpty(name))
        {
            return 0;
        }
        for (int i = 0; i < catalog.monsters.Length; i++)
        {
            Entry e = catalog.monsters[i];
            if (e != null && e.name == name)
            {
                return i + 1;
            }
        }
        return 0;
    }

    public static Entry Of(int monster)
    {
        MonsterCatalog catalog = Get();
        if (monster < 1 || catalog == null || catalog.monsters == null || catalog.monsters.Length < monster)
        {
            return null;
        }
        return catalog.monsters[monster - 1];
    }
}

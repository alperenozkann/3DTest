using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Turns recorded sword moves (CC0, mesh2motion / Quaternius) into the joints of the Scout.</summary>
public static class SwordMovesBuild
{
    private const string Source = "C:/UnityAssets/HeroCharacter/test_area_src/sword_moves.txt", Asset = "Assets/TestArea/Animations/SwordMoves.asset";

    private static readonly string[,] Names =
    {
        { "Hips", "pelvis" }, { "Spine", "spine_01" }, { "Chest", "spine_02" }, { "UpperChest", "spine_03" }, { "Neck", "neck_01" }, { "Head", "head" },
        { "LeftShoulder", "clavicle_l" }, { "LeftUpperArm", "upperarm_l" }, { "LeftLowerArm", "lowerarm_l" }, { "LeftHand", "hand_l" }, { "RightShoulder", "clavicle_r" }, { "RightUpperArm", "upperarm_r" }, { "RightLowerArm", "lowerarm_r" }, { "RightHand", "hand_r" },
        { "LeftUpperLeg", "thigh_l" }, { "LeftLowerLeg", "calf_l" }, { "LeftFoot", "foot_l" }, { "LeftToes", "ball_l" }, { "RightUpperLeg", "thigh_r" }, { "RightLowerLeg", "calf_r" }, { "RightFoot", "foot_r" }, { "RightToes", "ball_r" }
    };

    private static float N(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }

    [MenuItem("Tools/Scout/Build Sword Moves")]
    public static string Build()
    {
        string[] lines = File.ReadAllLines(Source);
        int count = int.Parse(lines[0].Split(' ')[1]);
        GameObject top = new GameObject("SwordFighter"); var bones = new List<Transform>(); var byName = new Dictionary<string, Transform>(); var skeleton = new List<SkeletonBone>();
        skeleton.Add(new SkeletonBone { name = top.name, position = Vector3.zero, rotation = Quaternion.identity, scale = Vector3.one });
        for (int i = 0; i < count; i++)
        {
            string[] w = lines[1 + i].Split(' '); Transform t = new GameObject(w[0]).transform;
            t.SetParent(w[1] == "-" ? top.transform : byName[w[1]], false);
            t.localPosition = new Vector3(N(w[2]), N(w[3]), N(w[4])); t.localRotation = new Quaternion(N(w[5]), N(w[6]), N(w[7]), N(w[8])); t.localScale = new Vector3(N(w[9]), N(w[10]), N(w[11]));
            bones.Add(t); byName[w[0]] = t; skeleton.Add(new SkeletonBone { name = w[0], position = t.localPosition, rotation = t.localRotation, scale = t.localScale });
        }
        var human = new List<HumanBone>();
        for (int i = 0; i < Names.GetLength(0); i++) human.Add(new HumanBone { humanName = Names[i, 0], boneName = Names[i, 1], limit = new HumanLimit { useDefaultValues = true } });
        Avatar avatar = AvatarBuilder.BuildHumanAvatar(top, new HumanDescription { human = human.ToArray(), skeleton = skeleton.ToArray(), upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f, armStretch = 0.05f, legStretch = 0.05f });
        string log = "avatar valid " + avatar.isValid + " human " + avatar.isHuman;

        GameObject scout = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Scout/Model/SK_Scout.fbx")); scout.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        Animator an = scout.GetComponent<Animator>(); var joints = new Transform[SwordMoves.Joints]; for (int i = 0; i < joints.Length; i++) joints[i] = an.GetBoneTransform(SwordMoves.Bones[i]);
        var from = new HumanPoseHandler(avatar, top.transform); var to = new HumanPoseHandler(an.avatar, scout.transform); HumanPose pose = new HumanPose();

        var made = new List<SwordMoves.Move>(); int pelvis = bones.IndexOf(byName["pelvis"]), at = 1 + count; Vector3 stand = Vector3.zero;
        while (at < lines.Length)
        {
            string[] w = lines[at++].Split(' '); if (w[0] != "move") break;
            int frames = int.Parse(w[2]); var m = new SwordMoves.Move { Name = w[1], Frames = frames, Rate = int.Parse(w[3]), Hips = new Vector3[frames], Turns = new Quaternion[frames * SwordMoves.Joints] };
            for (int f = 0; f < frames; f++)
            {
                string[] v = lines[at++].Split(' ');
                bones[pelvis].localPosition = new Vector3(N(v[0]), N(v[1]), N(v[2]));
                for (int i = 0; i < count; i++) bones[i].localRotation = new Quaternion(N(v[3 + i * 4]), N(v[4 + i * 4]), N(v[5 + i * 4]), N(v[6 + i * 4]));
                from.GetHumanPose(ref pose); to.SetHumanPose(ref pose);
                for (int j = 0; j < joints.Length; j++) { Quaternion q = j == 0 ? Quaternion.Inverse(scout.transform.rotation) * joints[j].rotation : joints[j].localRotation; int k = f * SwordMoves.Joints + j; if (f > 0 && Quaternion.Dot(m.Turns[k - SwordMoves.Joints], q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w); m.Turns[k] = q; }
                Vector3 h = scout.transform.InverseTransformPoint(joints[0].position); if (made.Count == 0 && f == 0) stand = h;
                m.Hips[f] = h - stand;
            }
            made.Add(m); log += "\n" + m.Name + " " + m.Length.ToString("F2") + " s";
        }
        log += "\nhips " + stand.ToString("F3");
        Object.DestroyImmediate(top); Object.DestroyImmediate(scout);

        SwordMoves asset = AssetDatabase.LoadAssetAtPath<SwordMoves>(Asset);
        if (asset == null) { asset = ScriptableObject.CreateInstance<SwordMoves>(); AssetDatabase.CreateAsset(asset, Asset); }
        asset.Moves = made.ToArray(); EditorUtility.SetDirty(asset);
        ScoutPlayer player = Object.FindFirstObjectByType<ScoutPlayer>();
        if (player != null) { var so = new SerializedObject(player); SerializedProperty p = so.FindProperty("swordMoves"); if (p != null) { p.objectReferenceValue = asset; so.ApplyModifiedProperties(); log += "\nplayer set"; } }
        AssetDatabase.SaveAssets();
        return log;
    }
}

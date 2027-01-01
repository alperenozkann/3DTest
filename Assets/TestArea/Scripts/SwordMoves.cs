using UnityEngine;

/// <summary>Moves of a real sword fighter, turned into the joints of the Scout: the hips against the way she faces, every other joint against its parent.</summary>
public class SwordMoves : ScriptableObject
{
    /// <summary>Hips, spine, chest, upper chest, neck, head, then shoulder, upper arm, forearm and hand, first left, then right.</summary>
    public const int Joints = 14;
    public static readonly HumanBodyBones[] Bones = { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head, HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand };

    [System.Serializable]
    public class Move
    {
        public string Name; public int Rate, Frames; public Vector3[] Hips; public Quaternion[] Turns;
        public float Length { get { return (Frames - 1) / (float)Rate; } }
    }

    public Move[] Moves = new Move[0];

    public int Find(string name) { for (int i = 0; i < Moves.Length; i++) if (Moves[i].Name == name) return i; return -1; }

    /// <summary>One instant of a move. Hips: shift against the relaxed stance.</summary>
    public void Sample(int move, float time, bool loop, Quaternion[] into, out Vector3 hips)
    {
        Move m = Moves[move];
        float t = loop ? Mathf.PingPong(time, m.Length) : Mathf.Clamp(time, 0f, m.Length), f = t * m.Rate;
        int a = Mathf.Min((int)f, m.Frames - 1), b = Mathf.Min(a + 1, m.Frames - 1); float u = f - a;
        for (int i = 0; i < Joints; i++) into[i] = Quaternion.Slerp(m.Turns[a * Joints + i], m.Turns[b * Joints + i], u);
        hips = Vector3.Lerp(m.Hips[a], m.Hips[b], u);
    }
}

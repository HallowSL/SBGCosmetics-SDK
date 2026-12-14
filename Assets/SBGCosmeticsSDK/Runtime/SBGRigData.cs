using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SBGCosmeticsSDK
{
    /// <summary>The Super Battle Golf player skeleton (Data/player_rig.json, extracted from the game's player prefab).</summary>
    [Serializable]
    public class SBGRigData
    {
        [Serializable]
        public class Bone
        {
            public string name;
            public string parent;
            public string path;
            public float[] pos;
            public float[] rot;
            public float[] scale;

            public Vector3 Position => pos != null && pos.Length >= 3 ? new Vector3(pos[0], pos[1], pos[2]) : Vector3.zero;
            public Quaternion Rotation => rot != null && rot.Length >= 4 ? new Quaternion(rot[0], rot[1], rot[2], rot[3]) : Quaternion.identity;
            public Vector3 Scale => scale != null && scale.Length >= 3 ? new Vector3(scale[0], scale[1], scale[2]) : Vector3.one;
        }

        public List<Bone> skeleton = new List<Bone>();
        /// <summary>Bone order of the body SkinnedMeshRenderer (64). Clothing meshes are baked in this order.</summary>
        public List<string> bodyBones = new List<string>();
        /// <summary>Bone order of the shoes SkinnedMeshRenderer (67).</summary>
        public List<string> shoeBones = new List<string>();

        public const string HeadCosmeticsRoot = "Head Cosmetics Root";

        public static SBGRigData Parse(string json)
        {
            var d = JsonUtility.FromJson<SBGRigData>(json);
            foreach (var b in d.skeleton)
                if (string.IsNullOrEmpty(b.parent)) b.parent = null;
            return d;
        }

        /// <summary>Rest pose as RestBones (paths relative to the rig root, i.e. starting with "Bones").</summary>
        public List<RestBone> RestBones() => skeleton.Select(b => new RestBone
        {
            path = b.path,
            position = b.Position,
            rotation = b.Rotation,
            scale = b.Scale,
        }).ToList();

        public Bone Find(string name) => skeleton.FirstOrDefault(b => b.name == name);

        /// <summary>World rest position of a bone relative to the rig root.</summary>
        public Matrix4x4 RestInRoot(string name)
        {
            var chain = new List<Bone>();
            for (var b = Find(name); b != null; b = b.parent == null ? null : Find(b.parent)) chain.Add(b);
            chain.Reverse();
            var m = Matrix4x4.identity;
            foreach (var b in chain) m *= Matrix4x4.TRS(b.Position, b.Rotation, b.Scale);
            return m;
        }
    }
}

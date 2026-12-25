using System.Collections.Generic;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// The pictures between two frames of a fighter in slow motion. Remembers the whole finished pose of the last two frames,
    /// with everything the view has done to it, and shows any point on the way from one to the other.
    /// </summary>
    public sealed class PoseBlend
    {
        /// <summary>Further than this in one frame is a new place and not a movement, in metres.</summary>
        const float Jump = 0.8f;

        struct Pose
        {
            public Vector3 At, Scale;
            public Quaternion Turn;
            public Vector3[] Places;
            public Quaternion[] Turns;
        }

        readonly Transform _root;
        readonly Transform[] _bones;
        Pose _was, _is;
        int _known;

        public PoseBlend(Transform root, Transform model)
        {
            _root = root;
            var bones = new List<Transform>();
            // ropes hang on the pose by themselves
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (!t.name.StartsWith(SpringBoneChain.Prefix)) bones.Add(t);
            _bones = bones.ToArray();
            _was = New();
            _is = New();
        }

        Pose New() => new Pose { Places = new Vector3[_bones.Length], Turns = new Quaternion[_bones.Length] };

        public void Forget() => _known = 0;

        /// <summary>The fighter as it stands now is the newest frame.</summary>
        public void Remember()
        {
            (_was, _is) = (_is, _was);
            _is.At = _root.position;
            _is.Turn = _root.rotation;
            _is.Scale = _root.localScale;
            for (int i = 0; i < _bones.Length; i++) _bones[i].GetLocalPositionAndRotation(out _is.Places[i], out _is.Turns[i]);
            if (_known < 2) _known++;
        }

        /// <summary>Shows the way from the frame before (0) to the newest one (1).</summary>
        public void Show(float between)
        {
            if (_known == 0) return;
            float t = _known < 2 || _was.Scale != _is.Scale || (_was.At - _is.At).sqrMagnitude > Jump * Jump ? 1f : Mathf.Clamp01(between);
            _root.localScale = _is.Scale;
            _root.SetPositionAndRotation(Vector3.Lerp(_was.At, _is.At, t), t >= 1f ? _is.Turn : Quaternion.Slerp(_was.Turn, _is.Turn, t));
            for (int i = 0; i < _bones.Length; i++)
                if (t >= 1f) _bones[i].SetLocalPositionAndRotation(_is.Places[i], _is.Turns[i]);
                else _bones[i].SetLocalPositionAndRotation(Vector3.Lerp(_was.Places[i], _is.Places[i], t), Quaternion.Slerp(_was.Turns[i], _is.Turns[i], t));
        }
    }
}

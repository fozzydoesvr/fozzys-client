using UnityEngine;

namespace FozzysModChecker
{
    public sealed class Smoother
    {
        Vector3 baseA, baseB, offA, offB, last;
        Quaternion rotA = Quaternion.identity, rotB = Quaternion.identity;
        int kind = -1;

        public Vector3 Position { get { return baseB + offB; } }
        public Vector3 Subject { get { return baseB; } }
        public Quaternion Rotation { get { return rotB; } }

        public static float Seconds(float level) { return level <= 0f ? 0f : 0.13f * Mathf.Pow(level, 1.4f); }

        static float Part(float seconds, float dt) { return seconds <= 0.001f ? 1f : 1f - Mathf.Exp(-2f * dt / seconds); }

        public void Move(Vector3 pos, Vector3 subject, int about, float seconds, float dt, bool snap)
        {
            if (snap || kind < 0 || about == kind && (subject - last).sqrMagnitude > 9f || (Position - pos).sqrMagnitude > 900f)
            {
                kind = about; last = baseA = baseB = subject; offA = offB = pos - subject;
                return;
            }
            if (about != kind)
            {
                Vector3 shift = baseB - subject;
                offA += shift; offB += shift;
                baseA = baseB = subject; kind = about;
            }
            last = subject;
            float k = Part(Mathf.Min(seconds * 0.25f, 0.3f), dt);
            baseA = Vector3.Lerp(baseA, subject, k); baseB = Vector3.Lerp(baseB, baseA, k);
            k = Part(seconds, dt);
            offA = Vector3.Lerp(offA, pos - subject, k); offB = Vector3.Lerp(offB, offA, k);
        }

        public void Turn(Quaternion rot, float seconds, float dt, bool snap)
        {
            if (snap) { rotA = rotB = rot; return; }
            float k = Part(seconds, dt);
            rotA = Quaternion.Slerp(rotA, rot, k); rotB = Quaternion.Slerp(rotB, rotA, k);
        }
    }
}
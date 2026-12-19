using UnityEngine;

namespace AUREX.Engine
{
    /// <summary>Pure geometry helper for a bounded two-bone arm reach.</summary>
    public static class AurexCharacterReachMath
    {
        public static bool TrySolveElbow(Vector3 shoulder, Vector3 currentElbow, Vector3 currentHand,
            Vector3 requestedTarget, Vector3 elbowHint, out Vector3 solvedElbow, out Vector3 clampedTarget)
        {
            solvedElbow = currentElbow;
            clampedTarget = currentHand;
            float upperLength = Vector3.Distance(shoulder, currentElbow);
            float lowerLength = Vector3.Distance(currentElbow, currentHand);
            if (upperLength < 0.001f || lowerLength < 0.001f) return false;

            Vector3 toTarget = requestedTarget - shoulder;
            float requestedDistance = toTarget.magnitude;
            if (requestedDistance < 0.0001f) return false;
            Vector3 axis = toTarget / requestedDistance;

            float maximum = upperLength + lowerLength - 0.005f;
            float minimum = Mathf.Abs(upperLength - lowerLength) + 0.005f;
            if (maximum <= 0.005f) return false;
            minimum = Mathf.Min(minimum, maximum);
            float distance = Mathf.Clamp(requestedDistance, minimum, maximum);
            clampedTarget = shoulder + axis * distance;

            Vector3 bend = elbowHint - shoulder;
            bend -= axis * Vector3.Dot(bend, axis);
            if (bend.sqrMagnitude < 0.000001f)
            {
                bend = currentElbow - shoulder;
                bend -= axis * Vector3.Dot(bend, axis);
            }
            if (bend.sqrMagnitude < 0.000001f)
            {
                bend = Vector3.Cross(axis, Vector3.up);
                if (bend.sqrMagnitude < 0.000001f) bend = Vector3.Cross(axis, Vector3.right);
            }
            if (bend.sqrMagnitude < 0.000001f) return false;
            bend.Normalize();

            float cosine = (upperLength * upperLength + distance * distance - lowerLength * lowerLength)
                / (2f * upperLength * distance);
            cosine = Mathf.Clamp(cosine, -1f, 1f);
            float sine = Mathf.Sqrt(Mathf.Max(0f, 1f - cosine * cosine));
            solvedElbow = shoulder + axis * (cosine * upperLength) + bend * (sine * upperLength);
            return true;
        }
    }
}
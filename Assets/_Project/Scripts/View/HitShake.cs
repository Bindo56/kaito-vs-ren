using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>One knock of the camera: which way, how far in metres as seen in the fight view, how long, and how far it tips.</summary>
    public readonly struct HitShake
    {
        public readonly Vector2 Way;
        public readonly float Metres, Seconds, Degrees;

        public HitShake(Vector2 way, float metres, float seconds, float degrees) { Way = way; Metres = metres; Seconds = seconds; Degrees = degrees; }

        const float BlockShare = 0.4f;

        // metres, seconds, degrees
        static readonly Vector3 Light = new Vector3(0.022f, 0.13f, 0.05f), Medium = new Vector3(0.045f, 0.17f, 0.12f), Heavy = new Vector3(0.095f, 0.24f, 0.30f),
            Special = new Vector3(0.115f, 0.28f, 0.45f), StrongSpecial = new Vector3(0.140f, 0.32f, 0.60f), SuperHit = new Vector3(0.130f, 0.22f, 0.60f),
            SuperLast = new Vector3(0.240f, 0.50f, 1.10f), Impact = new Vector3(0.190f, 0.40f, 0.80f), Slam = new Vector3(0.130f, 0.30f, 0.35f);
        /// <summary>The blow that ends the round.</summary>
        static readonly Vector3 RoundEnd = new Vector3(0.230f, 0.48f, 1.00f);

        static HitShake Of(Vector2 way, Vector3 size, float share = 1f) => new HitShake(way.normalized, size.x * share, size.y, size.z * share);

        /// <summary>A move that has landed. <paramref name="strength"/> is 0 light, 1 medium, 2 heavy; <paramref name="ahead"/> the way the attacker faces.</summary>
        public static HitShake For(string id, int strength, float ahead, bool blocked, bool last)
        {
            id ??= "";
            bool super = id.StartsWith("SA") || id == "CA", special = id.StartsWith("236") || id.StartsWith("623") || id.StartsWith("214");
            var size = id == "DI" ? Impact : super ? last ? SuperLast : SuperHit : special ? strength == 2 ? StrongSpecial : Special : strength == 2 ? Heavy : strength == 1 ? Medium : Light;
            return Of(WayOf(id, ahead), size, blocked ? BlockShare : 1f);
        }

        /// <summary>A body thrown onto the floor.</summary>
        public static HitShake Floor(bool thrown) => Of(Vector2.down, Slam, thrown ? 1f : 0.45f);

        public static HitShake KnockOut(string id, float ahead) => Of(WayOf(id ?? "", ahead), RoundEnd);

        /// <summary>The way the blow goes: up for a rising punch, down for a sweep and a kick from above, otherwise ahead.</summary>
        static Vector2 WayOf(string id, float ahead)
        {
            if (id.StartsWith("623") || id == "SA3" || id == "CA") return new Vector2(0.25f * ahead, 1f);
            if (id == "2HP") return new Vector2(0.4f * ahead, 1f);
            if (id == "2HK" || id.StartsWith("j")) return new Vector2(0.45f * ahead, -1f);
            return new Vector2(ahead, 0.12f);
        }

        /// <summary>Where the picture is, <paramref name="time"/> seconds after the knock: x and y in metres, z in degrees.</summary>
        public Vector3 At(float time)
        {
            if (time < 0f || time >= Seconds) return Vector3.zero;
            const float There = 14f, Across = 9f;
            float left = 1f - time / Seconds, fade = left * left;
            float swing = Mathf.Cos(time * There * 2f * Mathf.PI) * fade, side = Mathf.Sin(time * Across * 2f * Mathf.PI) * fade * 0.3f;
            Vector2 at = (Way * swing + new Vector2(-Way.y, Way.x) * side) * Metres;
            return new Vector3(at.x, at.y, Degrees * swing * (Way.x < 0f ? 1f : -1f));
        }
    }
}

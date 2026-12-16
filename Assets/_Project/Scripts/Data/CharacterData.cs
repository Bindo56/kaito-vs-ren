using System.Collections.Generic;
using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.Data
{
    /// <summary>A character: body hurtboxes and the move list. Baked once per match into a CharacterTable.</summary>
    [CreateAssetMenu(menuName = "Concept Haus/Character", fileName = "Character")]
    public sealed class CharacterData : ScriptableObject
    {
        public string displayName;

        [Header("Body hurtboxes (cm, facing right)")]
        public RectCm standHurtbox = new RectCm(-35f, 35f, 0f, 175f);
        public RectCm crouchHurtbox = new RectCm(-40f, 40f, 0f, 110f);
        public RectCm airHurtbox = new RectCm(-30f, 30f, 20f, 160f);
        [Tooltip("While juggled: the body is roughly horizontal.")]
        public RectCm juggleHurtbox = new RectCm(-60f, 60f, -10f, 80f);

        public List<MoveData> moves = new List<MoveData>();

        /// <summary>Bakes and validates; throws with every data error listed.</summary>
        public CharacterTable Bake()
        {
            var defs = new MoveDef[moves.Count];
            for (int i = 0; i < moves.Count; i++)
            {
                if (moves[i] == null) throw new System.ArgumentException($"{name}: move slot {i} is empty");
                defs[i] = moves[i].Bake();
            }
            var bodies = new CharacterTable.Bodies
            {
                Stand = standHurtbox.ToBox(),
                Crouch = crouchHurtbox.ToBox(),
                Air = airHurtbox.ToBox(),
                Juggle = juggleHurtbox.ToBox(),
            };
            return new CharacterTable(string.IsNullOrEmpty(displayName) ? name : displayName, defs, bodies);
        }

        public MoveData Find(string id) => moves.Find(m => m != null && m.id == id);
    }
}

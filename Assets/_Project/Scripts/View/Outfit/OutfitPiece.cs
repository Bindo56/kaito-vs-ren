using UnityEngine;

namespace ConceptHaus.Fighting.View.Outfit
{
    /// <summary>
    /// One clothing piece of the modular fighter (trousers, jacket, gloves, hair...): a skinned model exported
    /// on the shared fighter skeleton, the slot it fills, and the skin it covers. Made from the export manifest
    /// by the Modular Character builder; <see cref="ModularOutfit"/> wears it.
    /// </summary>
    [CreateAssetMenu(menuName = "Concept Haus/Outfit Piece", fileName = "OutfitPiece")]
    public sealed class OutfitPiece : ScriptableObject
    {
        [Tooltip("Model (FBX) with the piece's skinned mesh and its copy of the skeleton.")]
        public GameObject model;
        [Tooltip("Only one piece per slot is worn: wearing a piece replaces the one in its slot.")]
        public string slot;
        [Tooltip("Body areas this piece covers (bits of the body's UV3 hide channel: 1 legs, 2 torso, 4 hands, 8 feet). " +
                 "Covered skin is not drawn, so it can never poke through the cloth.")]
        public int hideBits;
        [Tooltip("Slots this piece covers completely (trousers hide the shorts).")]
        public string[] hidesSlots = new string[0];
    }
}

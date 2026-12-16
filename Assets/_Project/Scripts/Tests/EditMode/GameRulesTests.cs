using ConceptHaus.Fighting.Data;
using ConceptHaus.Fighting.Sim;
using NUnit.Framework;
using UnityEngine;

namespace ConceptHaus.Fighting.Tests
{
    public class GameRulesTests
    {
        [Test]
        public void DefaultAsset_BakesToTheSimDefaults()
        {
            var asset = ScriptableObject.CreateInstance<GameRules>();
            try
            {
                Assert.AreEqual(RulesTable.CreateDefault().Checksum, asset.Bake().Checksum);
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void JumpArc_LandsAfterExactlyJumpAirFrames()
        {
            var rules = RulesTable.CreateDefault();
            int y = 0, vy = rules.JumpVelocity, frames = 0;
            do
            {
                y += vy;
                vy -= rules.Gravity;
                frames++;
            } while (y > 0 && frames < 500);
            Assert.AreEqual(rules.Config.JumpAirFrames, frames);
        }

        [Test]
        public void ChangingAValue_ChangesTheChecksum()
        {
            var config = RulesConfig.Default;
            config.WalkForwardSpeed += 1;
            Assert.AreNotEqual(RulesTable.CreateDefault().Checksum, new RulesTable(config).Checksum);
        }
    }
}

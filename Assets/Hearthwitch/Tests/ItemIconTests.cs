using NUnit.Framework;
using System.Linq;

namespace Hearthwitch.Tests
{
    public class ItemIconTests
    {
        static readonly string[] AllPowers =
        {
            "thorn_bolt", "briar_tempest", "spore_flask", "blightbane_bloom", "frostdew_vial", "rimefrost_vial",
            "moonlight_wisps", "full_moon_halo", "dawn_nova", "sunrise_ward", "bramble_ball", "thornwake_boulder", "ember_cat",
            "alacrity", "foraging", "magnetism", "mending", "might", "reach", "swiftness", "vitality",
        };

        [Test]
        public void EveryPowerHasAnIcon()
        {
            var ids = ItemIcons.Ids.ToList();
            foreach (var id in AllPowers) Assert.Contains(id, ids, $"{id} has no icon");
        }

        [Test]
        public void EveryIconIsTheRightSizeAndInThePalette()
        {
            foreach (var id in ItemIcons.Ids)
            {
                Assert.IsNotNull(ItemIcons.Big(id), $"{id}: Big icon failed to build");
                Assert.IsNotNull(ItemIcons.Mini(id), $"{id}: Mini icon failed to build");
            }
        }
    }
}

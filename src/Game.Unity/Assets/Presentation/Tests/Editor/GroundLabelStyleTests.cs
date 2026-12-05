using Game.Core.Items;
using NUnit.Framework;

namespace Game.Presentation.Tests
{
    /// <summary>GroundLabelStyle.For: base id as text, colour by rarity.</summary>
    public class GroundLabelStyleTests
    {
        [Test]
        public void TheText_IsTheBaseId()
        {
            Assert.That(GroundLabelStyle.For("iron_ring", ItemRarity.Rare).Text, Is.EqualTo("iron_ring"));
        }

        [Test]
        public void TheColour_FollowsTheRarity()
        {
            Assert.That(GroundLabelStyle.For("a", ItemRarity.Normal).Color, Is.EqualTo(GroundLabelStyle.Normal));
            Assert.That(GroundLabelStyle.For("a", ItemRarity.Magic).Color, Is.EqualTo(GroundLabelStyle.Magic));
            Assert.That(GroundLabelStyle.For("a", ItemRarity.Rare).Color, Is.EqualTo(GroundLabelStyle.Rare));
        }

        [Test]
        public void NormalItems_AreWhite()
        {
            Assert.That(GroundLabelStyle.Normal, Is.EqualTo(UnityEngine.Color.white));
        }

        [Test]
        public void TheThreeRarities_LookDifferent()
        {
            Assert.That(GroundLabelStyle.Normal, Is.Not.EqualTo(GroundLabelStyle.Magic));
            Assert.That(GroundLabelStyle.Magic, Is.Not.EqualTo(GroundLabelStyle.Rare));
            Assert.That(GroundLabelStyle.Rare, Is.Not.EqualTo(GroundLabelStyle.Normal));
        }

        [Test]
        public void AnUnknownRarity_LooksNormal()
        {
            Assert.That(GroundLabelStyle.For("a", (ItemRarity)200).Color, Is.EqualTo(GroundLabelStyle.Normal));
        }

        [Test]
        public void AMissingBaseId_ShowsAQuestionMark()
        {
            Assert.That(GroundLabelStyle.For(null, ItemRarity.Normal).Text, Is.EqualTo("?"));
            Assert.That(GroundLabelStyle.For("", ItemRarity.Normal).Text, Is.EqualTo("?"));
        }
    }
}

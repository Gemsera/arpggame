using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Monsters;
using Game.Core.Skills;
using NUnit.Framework;

namespace Game.Core.Tests.Combat
{
    /// <summary>Death effects: a burst by gib set, an overlay by damage type, fallbacks, "none", replaces_burst, and gib sets on monsters.</summary>
    public class DeathEffectsTests
    {
        private static string J(string s) => s.Replace('\'', '"');

        private const string GibSets = "'gib_sets': ['flesh', 'bone', 'chitin', 'stone'], 'default_gib_set': 'flesh'";

        private const string Bursts =
            "'bursts': [{'gib_set': 'flesh', 'effect': 'burst_flesh'}, {'gib_set': 'bone', 'effect': 'burst_bone'}," +
            " {'effect': 'burst_generic'}]";

        private const string Overlays =
            "'overlays': [{'damage_type': 'fire', 'effect': 'overlay_embers'}," +
            " {'damage_type': 'cold', 'effect': 'overlay_shatter', 'replaces_burst': true}, {'effect': 'none'}]";

        private const string Valid = "{" + GibSets + ", " + Bursts + ", " + Overlays + "}";

        private static DeathEffectTable Load(params string[] jsons)
        {
            var files = new DataFile[jsons.Length];
            for (int i = 0; i < jsons.Length; i++)
                files[i] = new DataFile($"death_effects/file{i}.json", J(jsons[i]));
            return DeathEffectsLoader.Load(files);
        }

        private static DeathInfo Death(DamageType type) => new DeathInfo(type, Ailment.None, 0);

        private static int Gib(DeathEffectTable t, string id)
        {
            Assert.That(t.TryGetGibSet(id, out int index), Is.True, id);
            return index;
        }

        private static string Name(DeathEffectTable t, int index) => index >= 0 ? t.EffectId(index) : null;

        // --- resolving ---

        [Test]
        public void Loads_GibSetsAndDefault()
        {
            DeathEffectTable t = Load(Valid);

            Assert.That(t.IsEmpty, Is.False);
            Assert.That(t.GibSets, Is.EqualTo(new[] { "flesh", "bone", "chitin", "stone" }));
            Assert.That(t.DefaultGibSet, Is.EqualTo(0));
            Assert.That(t.TryGetGibSet("stone", out int stone), Is.True);
            Assert.That(stone, Is.EqualTo(3));
            Assert.That(t.TryGetGibSet("slime", out _), Is.False);
            Assert.That(t.TryGetGibSet(null!, out _), Is.False);
        }

        [Test]
        public void TheBurst_ComesFromTheGibSet_WithAFallback()
        {
            DeathEffectTable t = Load(Valid);

            Assert.That(Name(t, t.Resolve(Gib(t, "flesh"), Death(DamageType.Physical)).Burst), Is.EqualTo("burst_flesh"));
            Assert.That(Name(t, t.Resolve(Gib(t, "bone"), Death(DamageType.Physical)).Burst), Is.EqualTo("burst_bone"));
            Assert.That(Name(t, t.Resolve(Gib(t, "chitin"), Death(DamageType.Physical)).Burst), Is.EqualTo("burst_generic"));
            Assert.That(Name(t, t.Resolve(Gib(t, "stone"), Death(DamageType.Chaos)).Burst), Is.EqualTo("burst_generic"));
        }

        [Test]
        public void TheOverlay_ComesFromTheDamageType_AndNoneMeansNoOverlay()
        {
            DeathEffectTable t = Load(Valid);

            DeathEffect fire = t.Resolve(Gib(t, "bone"), Death(DamageType.Fire));
            DeathEffect physical = t.Resolve(Gib(t, "bone"), Death(DamageType.Physical));

            Assert.That(Name(t, fire.Overlay), Is.EqualTo("overlay_embers"));
            Assert.That(fire.HasBurst && fire.HasOverlay, Is.True);
            Assert.That(Name(t, fire.Burst), Is.EqualTo("burst_bone")); // both layers together
            Assert.That(physical.HasOverlay, Is.False);
            Assert.That(physical.Overlay, Is.EqualTo(-1));
            Assert.That(physical.HasBurst, Is.True);
        }

        [Test]
        public void AnOverlayThatReplacesTheBurst_IsTheWholeDeath()
        {
            DeathEffectTable t = Load(Valid);

            DeathEffect cold = t.Resolve(Gib(t, "flesh"), Death(DamageType.Cold));

            Assert.That(cold.OverlayReplacesBurst, Is.True);
            Assert.That(cold.HasBurst, Is.False);
            Assert.That(cold.Burst, Is.EqualTo(-1));
            Assert.That(Name(t, cold.Overlay), Is.EqualTo("overlay_shatter"));
        }

        [Test]
        public void EveryGibSetAndDamageType_Resolves()
        {
            DeathEffectTable t = Load(Valid);

            for (int g = 0; g < t.GibSets.Count; g++)
            {
                foreach (DamageType type in DamageTypes.All)
                {
                    DeathEffect e = t.Resolve(g, Death(type));
                    Assert.That(e.HasBurst || e.HasOverlay, Is.True, $"{t.GibSets[g]} {type}: plays nothing");
                    Assert.That(e.Burst, Is.LessThan(t.EffectIds.Count));
                    Assert.That(e.Overlay, Is.LessThan(t.EffectIds.Count));
                }
            }
        }

        [Test]
        public void EffectIds_AreListedOnce_AndNoneIsNotOne()
        {
            DeathEffectTable t = Load("{" + GibSets + ", 'bursts': [{'gib_set': 'bone', 'effect': 'same'}, {'effect': 'same'}]," +
                                      " 'overlays': [{'damage_type': 'fire', 'effect': 'same'}, {'effect': 'none'}]}");

            Assert.That(t.EffectIds, Is.EqualTo(new[] { "same" }));
        }

        [Test]
        public void ResolvableEffectIds_ListsEveryBurstAndOverlayThatCanPlay_InEffectIdOrder()
        {
            DeathEffectTable t = Load(Valid);

            Assert.That(t.ResolvableEffectIds,
                        Is.EqualTo(new[] { "burst_flesh", "burst_bone", "burst_generic", "overlay_embers", "overlay_shatter" }));
            Assert.That(t.ResolvableEffectIds, Does.Not.Contain(DeathEffectTable.NoneEffect));
        }

        [Test]
        public void ResolvableEffectIds_LeavesOutABurstThatEveryOverlayReplaces()
        {
            DeathEffectTable t = Load("{" + GibSets + ", 'bursts': [{'gib_set': 'bone', 'effect': 'burst_bone'}," +
                                      " {'effect': 'burst_generic'}], 'overlays': [{'effect': 'poof', 'replaces_burst': true}]}");

            Assert.That(t.EffectIds, Is.EqualTo(new[] { "burst_bone", "burst_generic", "poof" }));
            Assert.That(t.ResolvableEffectIds, Is.EqualTo(new[] { "poof" }));
        }

        [Test]
        public void ResolvableEffectIds_MatchesWhatResolveReturns()
        {
            DeathEffectTable t = Load(Valid);
            var resolved = new HashSet<string>();
            for (int g = 0; g < t.GibSets.Count; g++)
            {
                foreach (DamageType type in DamageTypes.All)
                {
                    DeathEffect e = t.Resolve(g, Death(type));
                    if (e.HasBurst) resolved.Add(t.EffectId(e.Burst));
                    if (e.HasOverlay) resolved.Add(t.EffectId(e.Overlay));
                }
            }

            Assert.That(t.ResolvableEffectIds, Is.EquivalentTo(resolved));
        }

        [Test]
        public void ResolvableEffectIds_EmptyTable_IsEmpty()
        {
            Assert.That(DeathEffectTable.Empty.ResolvableEffectIds, Is.Empty);
        }

        [Test]
        public void TheOverlayFallback_CanBeAnEffect_AndCanReplace()
        {
            DeathEffectTable t = Load("{" + GibSets + ", 'bursts': [{'effect': 'burst_generic'}]," +
                                      " 'overlays': [{'effect': 'poof', 'replaces_burst': true}]}");

            DeathEffect e = t.Resolve(0, Death(DamageType.Lightning));

            Assert.That(e.HasBurst, Is.False);
            Assert.That(Name(t, e.Overlay), Is.EqualTo("poof"));
        }

        [Test]
        public void Resolve_BadGibSet_Throws()
        {
            DeathEffectTable t = Load(Valid);

            Assert.Throws<ArgumentOutOfRangeException>(() => t.Resolve(-1, Death(DamageType.Fire)));
            Assert.Throws<ArgumentOutOfRangeException>(() => t.Resolve(4, Death(DamageType.Fire)));
            Assert.Throws<ArgumentOutOfRangeException>(() => t.Resolve(0, Death((DamageType)99)));
        }

        // --- empty ---

        [Test]
        public void NoFile_IsEmpty_AndResolvesNothing()
        {
            DeathEffectTable t = DeathEffectsLoader.Load(Array.Empty<DataFile>());

            Assert.That(t, Is.SameAs(DeathEffectTable.Empty));
            Assert.That(t.IsEmpty, Is.True);
            Assert.That(t.DefaultGibSet, Is.EqualTo(-1));
            var e = Assert.Throws<ArgumentOutOfRangeException>(() => t.Resolve(0, Death(DamageType.Fire)));
            Assert.That(e!.Message, Does.Contain("no death effect table"));
        }

        [Test]
        public void TwoFiles_AreAnError()
        {
            var e = Assert.Throws<DataLoadException>(() => Load(Valid, Valid));
            Assert.That(e!.Errors[0], Does.Contain("Expected one death effects file, found 2"));
        }

        // --- errors ---

        private const string OkOverlays = "'overlays': [{'effect': 'none'}]";
        private const string OkBursts = "'bursts': [{'effect': 'burst_generic'}]";

        [TestCase("{" + OkBursts + ", " + OkOverlays + ", 'default_gib_set': 'flesh'}", "'gib_sets' must be a non-empty array")]
        [TestCase("{'gib_sets': [], 'default_gib_set': 'flesh', " + OkBursts + ", " + OkOverlays + "}", "'gib_sets' must be a non-empty array")]
        [TestCase("{'gib_sets': ['flesh', 'flesh'], 'default_gib_set': 'flesh', " + OkBursts + ", " + OkOverlays + "}", "gib set 'flesh' is listed twice")]
        [TestCase("{'gib_sets': ['Flesh'], 'default_gib_set': 'Flesh', " + OkBursts + ", " + OkOverlays + "}", "each gib set must be an id")]
        [TestCase("{'gib_sets': ['flesh'], " + OkBursts + ", " + OkOverlays + "}", "missing 'default_gib_set'")]
        [TestCase("{'gib_sets': ['flesh'], 'default_gib_set': 'bone', " + OkBursts + ", " + OkOverlays + "}", "'default_gib_set' 'bone' isn't one of the gib sets")]
        [TestCase("{" + GibSets + ", " + OkOverlays + "}", "'bursts' must be a non-empty array")]
        [TestCase("{" + GibSets + ", 'bursts': [{'gib_set': 'bone', 'effect': 'b'}], " + OkOverlays + "}", "'bursts' needs one fallback rule")]
        [TestCase("{" + GibSets + ", 'bursts': [{'effect': 'a'}, {'effect': 'b'}], " + OkOverlays + "}", "there's already a fallback burst")]
        [TestCase("{" + GibSets + ", 'bursts': [{'gib_set': 'bone', 'effect': 'a'}, {'gib_set': 'bone', 'effect': 'b'}, {'effect': 'c'}], " + OkOverlays + "}", "gib set 'bone' already has a burst rule")]
        [TestCase("{" + GibSets + ", 'bursts': [{'gib_set': 'slime', 'effect': 'a'}, {'effect': 'c'}], " + OkOverlays + "}", "unknown gib set 'slime'")]
        [TestCase("{" + GibSets + ", 'bursts': [{'effect': 'none'}], " + OkOverlays + "}", "\"none\" is only for overlays")]
        [TestCase("{" + GibSets + ", 'bursts': [{'gib_set': 'bone'}, {'effect': 'c'}], " + OkOverlays + "}", "each burst rule needs an 'effect'")]
        [TestCase("{" + GibSets + ", 'bursts': [{'effect': 'Bad Id'}], " + OkOverlays + "}", "invalid effect id 'Bad Id'")]
        [TestCase("{" + GibSets + ", 'bursts': [{'effect': 'c', 'damage_type': 'fire'}], " + OkOverlays + "}", "unknown property 'damage_type'")]
        [TestCase("{" + GibSets + ", " + OkBursts + "}", "'overlays' must be a non-empty array")]
        [TestCase("{" + GibSets + ", " + OkBursts + ", 'overlays': [{'damage_type': 'fire', 'effect': 'e'}]}", "'overlays' needs one fallback rule")]
        [TestCase("{" + GibSets + ", " + OkBursts + ", 'overlays': [{'effect': 'none'}, {'effect': 'e'}]}", "there's already a fallback overlay")]
        [TestCase("{" + GibSets + ", " + OkBursts + ", 'overlays': [{'damage_type': 'fire', 'effect': 'e'}, {'damage_type': 'fire', 'effect': 'f'}, {'effect': 'none'}]}", "damage type 'fire' already has an overlay rule")]
        [TestCase("{" + GibSets + ", " + OkBursts + ", 'overlays': [{'damage_type': 'holy', 'effect': 'e'}, {'effect': 'none'}]}", "'damage_type' must be a damage type")]
        [TestCase("{" + GibSets + ", " + OkBursts + ", 'overlays': [{'damage_type': 'Fire', 'effect': 'e'}, {'effect': 'none'}]}", "'damage_type' must be a damage type")]
        [TestCase("{" + GibSets + ", " + OkBursts + ", 'overlays': [{'effect': 'none', 'replaces_burst': true}]}", "an overlay of \"none\" can't replace the burst")]
        [TestCase("{" + GibSets + ", " + OkBursts + ", 'overlays': [{'effect': 'e', 'replaces_burst': 'yes'}]}", "'replaces_burst' must be true or false")]
        [TestCase("{" + GibSets + ", " + OkBursts + ", 'overlays': [{'effect': 'none', 'ailment': 'frozen'}]}", "unknown property 'ailment'")]
        [TestCase("{" + GibSets + ", " + OkBursts + ", " + OkOverlays + ", 'sounds': []}", "unknown property 'sounds'")]
        [TestCase("[]", "root must be an object")]
        public void BadData_IsReported(string json, string expected)
        {
            var e = Assert.Throws<DataLoadException>(() => Load(json));

            Assert.That(e!.Message, Does.StartWith("Death effects data"));
            Assert.That(e.Errors, Has.Some.Contains(expected), string.Join("\n", e.Errors));
        }

        [Test]
        public void EveryError_IsReportedAtOnce()
        {
            var e = Assert.Throws<DataLoadException>(() => Load(
                "{" + GibSets + ", 'bursts': [{'gib_set': 'slime', 'effect': 'a'}], 'overlays': [{'damage_type': 'holy', 'effect': 'e'}]}"));

            // unknown gib set, no burst fallback, unknown damage type, no overlay fallback
            Assert.That(e!.Errors, Has.Count.EqualTo(4));
        }

        [Test]
        public void DeathEffect_IsBlittable()
        {
            Assert.That(RuntimeHelpers.IsReferenceOrContainsReferences<DeathEffect>(), Is.False);
        }

        // --- gib sets on monsters ---

        private static Dictionary<string, string> MonsterFolders(string monsters, bool withDeathEffects = true)
        {
            var folders = new Dictionary<string, string>
            {
                ["monster_levels"] = "{'columns': ['life', 'damage'], 'levels': [{'level': 1, 'life': 1, 'damage': 1}]}",
                ["monsters"] = "{'monsters': [" + monsters + "]}",
            };
            if (withDeathEffects)
                folders["death_effects"] = Valid;
            return folders;
        }

        [Test]
        public void Monster_NamesItsGibSet_OrGetsTheDefault()
        {
            GameData data = TestData.Load(MonsterFolders("{'id': 'skeleton', 'gib_set': 'bone'}, {'id': 'zombie'}"));

            MonsterDefinition skeleton = data.Monsters[data.Monsters.GetIndex("skeleton")];
            MonsterDefinition zombie = data.Monsters[data.Monsters.GetIndex("zombie")];
            Assert.That(data.DeathEffects.GibSets[skeleton.GibSet], Is.EqualTo("bone"));
            Assert.That(zombie.GibSet, Is.EqualTo(data.DeathEffects.DefaultGibSet));
        }

        [TestCase("{'id': 'imp', 'gib_set': 'slime'}", "monster 'imp': unknown gib set 'slime'")]
        [TestCase("{'id': 'imp', 'gib_set': 3}", "monster 'imp': 'gib_set' must be a gib set id")]
        public void Monster_BadGibSet_IsReported(string monster, string expected)
        {
            var e = Assert.Throws<DataLoadException>(() => TestData.Load(MonsterFolders(monster)));

            Assert.That(e!.Message, Does.StartWith("Monster data"));
            Assert.That(e.Errors, Has.Some.Contains(expected));
        }

        [Test]
        public void WithoutATable_AMonsterCantNameAGibSet_AndOthersGetMinusOne()
        {
            var e = Assert.Throws<DataLoadException>(() =>
                TestData.Load(MonsterFolders("{'id': 'imp', 'gib_set': 'bone'}", withDeathEffects: false)));
            Assert.That(e!.Errors, Has.Some.Contains("there's no death effect table"));

            GameData data = TestData.Load(MonsterFolders("{'id': 'imp'}", withDeathEffects: false));
            Assert.That(data.Monsters[0].GibSet, Is.EqualTo(-1));
        }

        // --- shipped data ---

        [Test]
        public void RepoData_EveryMonster_ResolvesForEveryDamageType()
        {
            GameData data = GameDataLoader.LoadFromDisk(TestData.FindDataRoot());

            foreach (MonsterDefinition m in data.Monsters.All)
            {
                Assert.That(m.GibSet, Is.GreaterThanOrEqualTo(0), m.Id);
                foreach (DamageType type in DamageTypes.All)
                {
                    DeathEffect e = data.DeathEffects.Resolve(m.GibSet, Death(type));
                    Assert.That(e.HasBurst || e.HasOverlay, Is.True, $"{m.Id} {type}");
                }
            }
        }

        [Test]
        public void RepoData_EveryEffectId_IsUsedBySomeGibSetAndDamageType()
        {
            DeathEffectTable t = GameDataLoader.LoadFromDisk(TestData.FindDataRoot()).DeathEffects;
            var used = new HashSet<int>();

            for (int g = 0; g < t.GibSets.Count; g++)
            {
                foreach (DamageType type in DamageTypes.All)
                {
                    DeathEffect e = t.Resolve(g, Death(type));
                    if (e.HasBurst) used.Add(e.Burst);
                    if (e.HasOverlay) used.Add(e.Overlay);
                }
            }

            Assert.That(used.Count, Is.EqualTo(t.EffectIds.Count));
        }
    }
}

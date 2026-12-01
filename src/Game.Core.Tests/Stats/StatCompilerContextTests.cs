using Game.Core.Data;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Stats
{
    public class StatCompilerContextTests
    {
        private const float Tol = 1e-4f;

        private static readonly StatSource Base = new StatSource(StatSourceKind.Base, 0);
        private static readonly StatSource Gear = new StatSource(StatSourceKind.Item, 1);

        private TagRegistry _tags;
        private StatRegistry _reg;
        private StatCompiler _compiler;
        private TagSet _projectile, _spell, _attack;

        [SetUp]
        public void SetUp()
        {
            _tags = TagDataLoader.Load(new[]
            {
                new DataFile("tags.json", "{\"tags\": [\"attack\", \"axe\", \"projectile\", \"spell\"]}"),
            });
            _projectile = _tags.ToSet("projectile");
            _spell = _tags.ToSet("spell");
            _attack = _tags.ToSet("attack");

            var b = new StatRegistryBuilder(_tags);
            b.Add(Rec("attack_strength", "flat", "attributes", null, "attack"));
            b.Add(Rec("damage", "flat", "offence", null));
            b.Add(Rec("damage_inc", "increased", "offence", "damage"));
            b.Add(Rec("projectile_damage_inc", "increased", "offence", "damage", "projectile"));
            b.Add(Rec("projectile_spell_damage_inc", "increased", "offence", "damage", "projectile", "spell"));
            b.Add(Rec("spell_damage_more", "more", "offence", "damage", "spell"));
            b.Add(Rec("axe_bonus", "flat", "offence", null, "axe"));
            b.Add(Rec("axe_bonus_inc", "increased", "offence", "axe_bonus"));
            b.Add(Rec("projectiles_fork", "flag", "offence", null, "projectile"));
            _reg = b.Build();
            _compiler = new StatCompiler(_reg);
        }

        private static StatRecord Rec(string id, string kind, string stage, string target, params string[] requires)
            => new StatRecord(id, kind, stage, target, requires, "test");

        private int I(string id) => _reg.GetIndex(id);

        private StatCollection Damage100()
        {
            var s = new StatCollection(_reg);
            s.Add(I("damage"), 100f, Base);
            return s;
        }

        [Test]
        public void EmptyContext_SkipsStatsWithRequires()
        {
            var s = Damage100();
            s.Add(I("damage_inc"), 50f, Gear);
            s.Add(I("projectile_damage_inc"), 50f, Gear);

            CompiledStats c = _compiler.Compile(s);
            Assert.That(c[I("damage")], Is.EqualTo(150f).Within(Tol));
            Assert.That(c[I("projectile_damage_inc")], Is.EqualTo(0f));
        }

        [Test]
        public void MatchingContext_AppliesThem()
        {
            var s = Damage100();
            s.Add(I("damage_inc"), 50f, Gear);
            s.Add(I("projectile_damage_inc"), 50f, Gear);

            CompiledStats c = _compiler.Compile(s, _projectile);
            Assert.That(c[I("damage")], Is.EqualTo(200f).Within(Tol));
            Assert.That(c[I("projectile_damage_inc")], Is.EqualTo(50f).Within(Tol));
        }

        [Test]
        public void Requires_NeedsEveryTag()
        {
            var s = Damage100();
            s.Add(I("projectile_spell_damage_inc"), 100f, Gear);

            Assert.That(_compiler.Compile(s, _projectile)[I("damage")], Is.EqualTo(100f).Within(Tol));
            Assert.That(_compiler.Compile(s, _projectile | _spell)[I("damage")], Is.EqualTo(200f).Within(Tol));
        }

        [Test]
        public void ExtraContextTags_DoNoHarm()
        {
            var s = Damage100();
            s.Add(I("projectile_damage_inc"), 50f, Gear);

            TagSet context = _projectile | _spell | _tags.ToSet("axe");
            Assert.That(_compiler.Compile(s, context)[I("damage")], Is.EqualTo(150f).Within(Tol));
        }

        [Test]
        public void More_WithUnmetRequires_IsSkipped()
        {
            var s = Damage100();
            s.Add(I("spell_damage_more"), 20f, Gear);

            CompiledStats sheet = _compiler.Compile(s);
            Assert.That(sheet[I("damage")], Is.EqualTo(100f).Within(Tol));
            Assert.That(sheet[I("spell_damage_more")], Is.EqualTo(0f));

            CompiledStats spell = _compiler.Compile(s, _spell);
            Assert.That(spell[I("damage")], Is.EqualTo(120f).Within(Tol));
            Assert.That(spell[I("spell_damage_more")], Is.EqualTo(20f).Within(Tol));
        }

        [Test]
        public void Flag_WithUnmetRequires_IsZero()
        {
            var s = new StatCollection(_reg);
            s.Add(I("projectiles_fork"), 1f, Gear);

            Assert.That(_compiler.Compile(s).Has(I("projectiles_fork")), Is.False);
            Assert.That(_compiler.Compile(s, _projectile).Has(I("projectiles_fork")), Is.True);
        }

        [Test]
        public void Flat_WithUnmetRequires_IsZero_EvenWithModifiers()
        {
            var s = new StatCollection(_reg);
            s.Add(I("axe_bonus"), 10f, Gear);
            s.Add(I("axe_bonus_inc"), 100f, Gear);

            Assert.That(_compiler.Compile(s)[I("axe_bonus")], Is.EqualTo(0f));
            Assert.That(_compiler.Compile(s, _tags.ToSet("axe"))[I("axe_bonus")], Is.EqualTo(20f).Within(Tol));
        }

        [Test]
        public void Per_ReadingUnmetStat_ContributesNothing()
        {
            // damage: 100 + floor(attack_strength / 10) × 5
            var s = Damage100();
            s.Add(I("attack_strength"), 30f, Base);
            s.AddPer(I("damage"), 5f, I("attack_strength"), 10f, Gear);

            Assert.That(_compiler.Compile(s)[I("damage")], Is.EqualTo(100f).Within(Tol));
            Assert.That(_compiler.Compile(s, _attack)[I("damage")], Is.EqualTo(115f).Within(Tol));
        }

        [Test]
        public void SameCollection_DifferentContexts()
        {
            var s = Damage100();
            s.Add(I("projectile_damage_inc"), 40f, Gear);
            s.Add(I("spell_damage_more"), 50f, Gear);

            Assert.That(_compiler.Compile(s)[I("damage")], Is.EqualTo(100f).Within(Tol));
            Assert.That(_compiler.Compile(s, _projectile)[I("damage")], Is.EqualTo(140f).Within(Tol));
            Assert.That(_compiler.Compile(s, _projectile | _spell)[I("damage")], Is.EqualTo(210f).Within(Tol));
        }

        [Test]
        public void Result_RecordsContext()
        {
            var result = new CompiledStats(_reg);

            _compiler.CompileInto(Damage100(), result, _projectile);
            Assert.That(result.Context, Is.EqualTo(_projectile));

            _compiler.CompileInto(Damage100(), result);
            Assert.That(result.Context, Is.EqualTo(TagSet.Empty));
        }

        [Test]
        public void CompileInto_SwitchingContext_ClearsOldValues()
        {
            var s = new StatCollection(_reg);
            s.Add(I("projectiles_fork"), 1f, Gear);
            var result = new CompiledStats(_reg);

            _compiler.CompileInto(s, result, _projectile);
            _compiler.CompileInto(s, result, TagSet.Empty);

            Assert.That(result.Has(I("projectiles_fork")), Is.False);
        }
    }
}
using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Skills;
using Game.Core.Stats;
using NUnit.Framework;

namespace Game.Core.Tests.Skills
{
    /// <summary>CompiledSkillCache: hits for the same version, empty after a version change.</summary>
    public class CompiledSkillCacheTests
    {
        private static Dictionary<string, string> Folders() => new Dictionary<string, string>
        {
            ["tags"] = "{'tags': ['spell', 'projectile', 'fire']}",
            ["stats"] = "{'stats': [{'id': 'base_cast_time', 'kind': 'flat', 'stage': 'offence', 'decimals': 2, 'skill': true}]}",
            ["skills"] = "{'skills': [{'id': 'bolt', 'tags': ['spell', 'projectile', 'fire'], 'delivery': 'projectile'," +
                         " 'stats': [{'stat': 'base_cast_time', 'value': 1}], 'levels': [{'level': 1, 'stats': []}]}]}",
        };

        private GameData _data;
        private SkillCompiler _compiler;

        [SetUp]
        public void SetUp()
        {
            _data = TestData.Load(Folders());
            _compiler = new SkillCompiler(_data);
        }

        /// <summary>A new compiled skill each call, so instances can be told apart.</summary>
        private CompiledSkill Compile() => _compiler.Compile(new StatCollection(_data.Stats), _data.Skills[0], 1, SkillBase.None);

        [Test]
        public void Empty_HasNothing()
        {
            var cache = new CompiledSkillCache();

            Assert.That(cache.TryGet(0, 0, out CompiledSkill skill), Is.False);
            Assert.That(skill, Is.Null);
            Assert.That(cache.Count, Is.EqualTo(0));
        }

        [Test]
        public void SameVersion_ReturnsWhatWasSet()
        {
            var cache = new CompiledSkillCache();
            CompiledSkill a = Compile(), b = Compile();

            cache.Set(5, 0, a);
            cache.Set(5, 3, b);

            Assert.That(cache.TryGet(5, 0, out CompiledSkill got), Is.True);
            Assert.That(got, Is.SameAs(a));
            Assert.That(cache.TryGet(5, 3, out got), Is.True);
            Assert.That(got, Is.SameAs(b));
            Assert.That(cache.TryGet(5, 1, out _), Is.False);
            Assert.That(cache.Count, Is.EqualTo(2));
        }

        [Test]
        public void AnotherVersion_EmptiesTheCache()
        {
            var cache = new CompiledSkillCache();
            cache.Set(5, 0, Compile());
            cache.Set(5, 1, Compile());

            Assert.That(cache.TryGet(6, 0, out _), Is.False);
            Assert.That(cache.Count, Is.EqualTo(0));
            Assert.That(cache.TryGet(5, 1, out _), Is.False); // going back doesn't bring old entries back
        }

        [Test]
        public void SetWithAnotherVersion_EmptiesTheCacheFirst()
        {
            var cache = new CompiledSkillCache();
            cache.Set(5, 0, Compile());
            CompiledSkill fresh = Compile();

            cache.Set(6, 1, fresh);

            Assert.That(cache.Count, Is.EqualTo(1));
            Assert.That(cache.TryGet(6, 0, out _), Is.False);
            Assert.That(cache.TryGet(6, 1, out CompiledSkill got), Is.True);
            Assert.That(got, Is.SameAs(fresh));
        }

        [Test]
        public void Set_Again_Replaces()
        {
            var cache = new CompiledSkillCache();
            CompiledSkill second = Compile();
            cache.Set(1, 0, Compile());

            cache.Set(1, 0, second);

            Assert.That(cache.TryGet(1, 0, out CompiledSkill got), Is.True);
            Assert.That(got, Is.SameAs(second));
            Assert.That(cache.Count, Is.EqualTo(1));
        }

        [Test]
        public void Version0_And_NegativeVersions_WorkLikeAnyOther()
        {
            var cache = new CompiledSkillCache();
            CompiledSkill s = Compile();

            cache.Set(0, 0, s);
            Assert.That(cache.TryGet(0, 0, out _), Is.True);
            cache.Set(-1, 0, s);
            Assert.That(cache.TryGet(-1, 0, out _), Is.True);
            Assert.That(cache.TryGet(0, 0, out _), Is.False);
        }

        [Test]
        public void Clear_EmptiesIt()
        {
            var cache = new CompiledSkillCache();
            cache.Set(1, 0, Compile());

            cache.Clear();

            Assert.That(cache.Count, Is.EqualTo(0));
            Assert.That(cache.TryGet(1, 0, out _), Is.False);
        }

        [Test]
        public void Set_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new CompiledSkillCache().Set(0, 0, null!));
        }
    }
}

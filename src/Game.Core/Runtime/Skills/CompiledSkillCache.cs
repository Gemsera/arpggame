using System;
using System.Collections.Generic;

namespace Game.Core.Skills
{
    /// <summary>
    /// Compiled skills by skill index, valid for one version of their owner (<see cref="Game.Core.Stats.StatOwner.Version"/>).
    /// Asking with another version empties the cache first, so a change anywhere in the owner recompiles every skill
    /// on its next read, and nothing stale is ever returned.
    /// </summary>
    public sealed class CompiledSkillCache
    {
        private readonly Dictionary<int, CompiledSkill> _skills = new Dictionary<int, CompiledSkill>();
        private int _version;
        private bool _hasVersion;

        /// <summary>How many skills are cached for the current version.</summary>
        public int Count => _skills.Count;

        /// <summary>The cached skill for this version; false if there is none (or the version changed).</summary>
        public bool TryGet(int version, int skillIndex, out CompiledSkill skill)
        {
            UseVersion(version);
            return _skills.TryGetValue(skillIndex, out skill);
        }

        /// <summary>Caches a compiled skill for this version, replacing any cached one.</summary>
        public void Set(int version, int skillIndex, CompiledSkill skill)
        {
            if (skill == null)
                throw new ArgumentNullException(nameof(skill));
            UseVersion(version);
            _skills[skillIndex] = skill;
        }

        /// <summary>Empties the cache.</summary>
        public void Clear()
        {
            _skills.Clear();
            _hasVersion = false;
        }

        private void UseVersion(int version)
        {
            if (_hasVersion && _version == version)
                return;
            _skills.Clear();
            _version = version;
            _hasVersion = true;
        }
    }
}

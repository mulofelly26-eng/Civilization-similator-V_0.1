using System;
using System.Runtime.CompilerServices;

namespace SimulationCore
{
    public enum SkillType
    {
        Foraging = 0,
        Hunting = 1,
        Evasion = 2,
        Combat = 3,
        Endurance = 4
    }

    // Tracks XP progress and computes level-based multipliers for CharacterSkills.
    public static class SkillProgression
    {
        public const int MinLevel = 1;
        public const int MaxLevel = 10;
        private const float BonusPerLevelAboveOne = 0.04f;

        private sealed class XpState
        {
            public int ForagingXp;
            public int HuntingXp;
            public int EvasionXp;
            public int CombatXp;
            public int EnduranceXp;
        }

        private static readonly ConditionalWeakTable<CharacterSkills, XpState> _xpBySkills =
            new ConditionalWeakTable<CharacterSkills, XpState>();

        public static int GetXpRequiredForNextLevel(int currentLevel)
        {
            int clampedLevel = ClampLevel(currentLevel);
            if (clampedLevel >= MaxLevel) return int.MaxValue;
            return 10 * clampedLevel;
        }

        public static int GetXp(CharacterSkills skills, SkillType skillType)
        {
            if (skills == null) return 0;
            XpState xp = _xpBySkills.GetOrCreateValue(skills);

            switch (skillType)
            {
                case SkillType.Foraging: return xp.ForagingXp;
                case SkillType.Hunting: return xp.HuntingXp;
                case SkillType.Evasion: return xp.EvasionXp;
                case SkillType.Combat: return xp.CombatXp;
                case SkillType.Endurance: return xp.EnduranceXp;
                default: return 0;
            }
        }

        public static int GetLevel(CharacterSkills skills, SkillType skillType)
        {
            if (skills == null) return MinLevel;

            switch (skillType)
            {
                case SkillType.Foraging: return ClampLevel(skills.Foraging);
                case SkillType.Hunting: return ClampLevel(skills.Hunting);
                case SkillType.Evasion: return ClampLevel(skills.Evasion);
                case SkillType.Combat: return ClampLevel(skills.Combat);
                case SkillType.Endurance: return ClampLevel(skills.Endurance);
                default: return MinLevel;
            }
        }

        public static bool GainXp(CharacterSkills skills, SkillType skillType, int xpAmount = 1)
        {
            if (skills == null || xpAmount <= 0) return false;

            XpState xp = _xpBySkills.GetOrCreateValue(skills);
            int level = GetLevel(skills, skillType);

            if (level >= MaxLevel)
            {
                skills.Foraging = ClampLevel(skills.Foraging);
                skills.Hunting = ClampLevel(skills.Hunting);
                skills.Evasion = ClampLevel(skills.Evasion);
                skills.Combat = ClampLevel(skills.Combat);
                skills.Endurance = ClampLevel(skills.Endurance);
                return false;
            }

            int currentXp = GetXp(skills, skillType) + xpAmount;
            bool leveledUp = false;

            while (level < MaxLevel)
            {
                int needed = GetXpRequiredForNextLevel(level);
                if (currentXp < needed) break;

                currentXp -= needed;
                level++;
                leveledUp = true;
            }

            SetXp(xp, skillType, level >= MaxLevel ? 0 : currentXp);
            SetLevel(skills, skillType, level);
            return leveledUp;
        }

        // Returns +4% per level above 1 (e.g. level 1 -> 1.00, level 3 -> 1.08).
        public static float GetPositiveBonusMultiplier(CharacterSkills skills, SkillType skillType)
        {
            int level = GetLevel(skills, skillType);
            return 1f + BonusPerLevelAboveOne * (level - MinLevel);
        }

        // Returns -4% per level above 1, clamped at 0.20f minimum (e.g. level 1 -> 1.00, level 6 -> 0.80).
        public static float GetReducedDrainMultiplier(CharacterSkills skills, SkillType skillType)
        {
            int level = GetLevel(skills, skillType);
            float raw = 1f - BonusPerLevelAboveOne * (level - MinLevel);
            return raw < 0.20f ? 0.20f : raw;
        }

        private static void SetXp(XpState xp, SkillType skillType, int value)
        {
            switch (skillType)
            {
                case SkillType.Foraging: xp.ForagingXp = value; break;
                case SkillType.Hunting: xp.HuntingXp = value; break;
                case SkillType.Evasion: xp.EvasionXp = value; break;
                case SkillType.Combat: xp.CombatXp = value; break;
                case SkillType.Endurance: xp.EnduranceXp = value; break;
            }
        }

        private static void SetLevel(CharacterSkills skills, SkillType skillType, int level)
        {
            int clamped = ClampLevel(level);
            switch (skillType)
            {
                case SkillType.Foraging: skills.Foraging = clamped; break;
                case SkillType.Hunting: skills.Hunting = clamped; break;
                case SkillType.Evasion: skills.Evasion = clamped; break;
                case SkillType.Combat: skills.Combat = clamped; break;
                case SkillType.Endurance: skills.Endurance = clamped; break;
            }
        }

        private static int ClampLevel(int level)
        {
            if (level < MinLevel) return MinLevel;
            if (level > MaxLevel) return MaxLevel;
            return level;
        }
    }
}
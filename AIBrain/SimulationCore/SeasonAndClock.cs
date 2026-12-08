namespace SimulationCore
{
    public enum SeasonType
    {
        Cold = 0,
        Hot = 1
    }

    // Tracks seasonal day/night durations in real/simulated seconds.
    public class SeasonAndClock
    {
        public SeasonType Season { get; set; }
        public float ElapsedInDaySeconds { get; set; }
        public float MonthLengthSeconds { get; set; }
        public float ElapsedInSeasonSeconds { get; set; }

        public SeasonAndClock(
            SeasonType initialSeason = SeasonType.Cold,
            float monthLengthSeconds = 1800f) // 30 mins per month default if tracked by time
        {
            Season = initialSeason;
            MonthLengthSeconds = monthLengthSeconds;
        }

        // Cold season: 3 min (180s) day, 2 min (120s) night.
        // Hot season: 2 min (120s) day, 3 min (180s) night.
        public float DayDurationSeconds => Season == SeasonType.Cold ? 180f : 120f;
        public float NightDurationSeconds => Season == SeasonType.Cold ? 120f : 180f;

        public bool IsNight => ElapsedInDaySeconds < NightDurationSeconds;

        public void Advance(float deltaSeconds)
        {
            if (deltaSeconds <= 0f) return;

            ElapsedInDaySeconds += deltaSeconds;
            while (ElapsedInDaySeconds >= DayDurationSeconds)
            {
                ElapsedInDaySeconds -= DayDurationSeconds;
            }

            if (MonthLengthSeconds > 0f)
            {
                ElapsedInSeasonSeconds += deltaSeconds;
                float sixMonthsSeconds = MonthLengthSeconds * 6f;
                if (ElapsedInSeasonSeconds >= sixMonthsSeconds)
                {
                    ElapsedInSeasonSeconds -= sixMonthsSeconds;
                    Season = Season == SeasonType.Cold ? SeasonType.Hot : SeasonType.Cold;
                }
            }
        }
    }
}
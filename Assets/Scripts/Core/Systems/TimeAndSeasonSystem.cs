using System;
using WhereKingdomsGrow.Core.Model;

namespace WhereKingdomsGrow.Core.Systems
{
    public class TimeAndSeasonSystem
    {
        public const float RealSecondsPerGameDay = 180f;
        public const int DaysPerSeason = 3;

        public float TimeOfDay { get; set; } = 7.5f; // Start at pleasant 07:30 morning
        public int DayOfSeason { get; set; } = 1;
        public Season CurrentSeason { get; set; } = Season.Spring;
        public int Year { get; set; } = 1;
        public float SpeedMultiplier { get; set; } = 1f; // 0, 1, 2, 4
        public WeatherType CurrentWeather { get; set; } = WeatherType.Clear;

        private float _weatherTimer = 45f;

        public event Action<int> OnNewDay;
        public event Action<Season, int> OnSeasonChanged;

        public bool IsEveningSocialTime => TimeOfDay >= 17.5f && TimeOfDay < 21.5f;
        public bool IsSleepTime => TimeOfDay >= 21.5f || TimeOfDay < 5.8f;
        public bool IsWorkTime => TimeOfDay >= 6.0f && TimeOfDay < 17.5f;
        public bool AreLanternsLit => TimeOfDay >= 17.6f || TimeOfDay < 6.2f;

        /// <summary>
        /// Ambient temperature in Celsius, shaping winter warmth & firewood usage.
        /// </summary>
        public float AmbientTemperatureC
        {
            get
            {
                float seasonBase = CurrentSeason switch
                {
                    Season.Spring => 21f,
                    Season.Summer => 29f,
                    Season.Autumn => 19f,
                    Season.Winter => 4f,
                    _ => 20f
                };
                float diurnal = (float)Math.Sin((TimeOfDay - 7f) / 24f * Math.PI * 2.0) * 4.5f;
                float weatherDelta = CurrentWeather == WeatherType.Rain ? -2.5f
                    : (CurrentWeather == WeatherType.Snow ? -5f : 0f);
                return seasonBase + diurnal + weatherDelta;
            }
        }

        public float SeasonProgress01 => ((DayOfSeason - 1) + TimeOfDay / 24f) / DaysPerSeason;

        public float WinterBlend
        {
            get
            {
                if (CurrentSeason == Season.Winter) return 0.85f + 0.15f * (float)Math.Sin(SeasonProgress01 * Math.PI);
                if (CurrentSeason == Season.Autumn && SeasonProgress01 > 0.75f) return (SeasonProgress01 - 0.75f) * 1.2f;
                if (CurrentSeason == Season.Spring && SeasonProgress01 < 0.2f) return (0.2f - SeasonProgress01) * 1.5f;
                return 0f;
            }
        }

        public float AutumnBlend
        {
            get
            {
                if (CurrentSeason == Season.Autumn) return 0.75f + 0.25f * (float)Math.Sin(SeasonProgress01 * Math.PI);
                if (CurrentSeason == Season.Summer && SeasonProgress01 > 0.75f) return (SeasonProgress01 - 0.75f) * 2.0f;
                return 0f;
            }
        }

        public void Tick(float simDeltaSeconds, Random rng)
        {
            if (simDeltaSeconds <= 0f) return;

            float hoursAdded = (simDeltaSeconds / RealSecondsPerGameDay) * 24f;
            TimeOfDay += hoursAdded;

            while (TimeOfDay >= 24f)
            {
                TimeOfDay -= 24f;
                DayOfSeason++;
                if (DayOfSeason > DaysPerSeason)
                {
                    DayOfSeason = 1;
                    int nextSeason = ((int)CurrentSeason + 1) % 4;
                    CurrentSeason = (Season)nextSeason;
                    if (CurrentSeason == Season.Spring)
                        Year++;
                    OnSeasonChanged?.Invoke(CurrentSeason, Year);
                }
                OnNewDay?.Invoke(DayOfSeason);
            }

            _weatherTimer -= simDeltaSeconds;
            if (_weatherTimer <= 0f)
            {
                _weatherTimer = 35f + (float)rng.NextDouble() * 45f;
                RollWeather(rng);
            }
        }

        private void RollWeather(Random rng)
        {
            double r = rng.NextDouble();
            CurrentWeather = CurrentSeason switch
            {
                Season.Spring => r < 0.55 ? WeatherType.Clear : (r < 0.78 ? WeatherType.Cloudy : WeatherType.Rain),
                Season.Summer => r < 0.62 ? WeatherType.Clear : (r < 0.80 ? WeatherType.Cloudy : WeatherType.Rain),
                Season.Autumn => r < 0.65 ? WeatherType.Clear : (r < 0.88 ? WeatherType.Cloudy : WeatherType.Rain),
                Season.Winter => r < 0.35 ? WeatherType.Clear : (r < 0.62 ? WeatherType.Cloudy : WeatherType.Snow),
                _ => WeatherType.Clear
            };
        }

        public string FormatClock()
        {
            int h = Math.Max(0, Math.Min(23, (int)TimeOfDay));
            int m = Math.Max(0, Math.Min(59, (int)((TimeOfDay - h) * 60f)));
            return $"{h:00}:{m:00}";
        }
    }
}

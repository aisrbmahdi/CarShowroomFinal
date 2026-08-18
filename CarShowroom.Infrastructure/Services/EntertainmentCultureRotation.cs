using System;
using System.Collections.Generic;
using CarShowroom.Models;
using CarShowroom.Domain.Entities;

namespace CarShowroom.Helpers
{
    public static class EntertainmentCultureRotation
    {
        public const int WeeklyBatchSize = 7;

        public static int WeekSeed(int salt = 0)
        {
            return EntertainmentContentCatalog.DaySeed(salt) / 7;
        }

        public static int WeekOfYearDisplay(int salt = 0) => (WeekSeed(salt) % 52) + 1;

        public static T PickWeekly<T>(IReadOnlyList<T> items, int salt = 0)
        {
            if (items.Count == 0) return default!;
            return items[WeekSeed(salt) % items.Count];
        }

        public static List<T> PickWeeklyBatch<T>(IReadOnlyList<T> items, int count, int salt = 0)
        {
            var result = new List<T>();
            if (items.Count == 0) return result;

            var start = (WeekSeed(salt) * count) % items.Count;
            for (var i = 0; i < count; i++)
                result.Add(items[(start + i) % items.Count]);
            return result;
        }

        public static EntertainmentCultureViewModel BuildCulturePage()
        {
            var proverbs = EntertainmentCultureLibrary.Proverbs;
            var poems = EntertainmentCultureLibrary.Poems;
            var riddles = EntertainmentCultureLibrary.Riddles;

            return new EntertainmentCultureViewModel
            {
                WeekLabel = $"هفته {WeekOfYearDisplay()} از چرخه سالانه",
                PoolInfo = $"{proverbs.Count} ضرب‌المثل · {poems.Count} شعر · {riddles.Count} معما",
                FeaturedProverb = PickWeekly(proverbs, 0),
                FeaturedPoem = PickWeekly(poems, 1),
                WeeklyProverbs = PickWeeklyBatch(proverbs, WeeklyBatchSize, 2),
                WeeklyPoems = PickWeeklyBatch(poems, WeeklyBatchSize, 3),
                WeeklyRiddles = PickWeeklyBatch(riddles, WeeklyBatchSize, 4),
            };
        }

        public static List<EntertainmentStoryItem> GetWeeklyStories(int count = 5)
        {
            return PickWeeklyBatch(EntertainmentCultureLibrary.Stories, count, 5);
        }
    }
}

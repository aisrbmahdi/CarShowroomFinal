using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace CarShowroom.Helpers
{
    /// <summary>One page of a filtered IQueryable, plus optional key-then-load for heavy Includes.</summary>
    public class PaginatedList<T> : List<T>
    {
        public int PageIndex { get; }
        public int TotalPages { get; }
        public int TotalCount { get; }
        public int PageSize { get; }

        public bool HasPreviousPage => PageIndex > 1;
        public bool HasNextPage => PageIndex < TotalPages;

        public int StartItem => TotalCount == 0 ? 0 : ((PageIndex - 1) * PageSize) + 1;
        public int EndItem => Math.Min(PageIndex * PageSize, TotalCount);

        public PaginatedList(List<T> items, int count, int pageIndex, int pageSize)
        {
            PageIndex = pageIndex < 1 ? 1 : pageIndex;
            PageSize = pageSize;
            TotalCount = count;
            TotalPages = count == 0 ? 1 : (int)Math.Ceiling(count / (double)pageSize);
            AddRange(items);
        }

        public static async Task<PaginatedList<T>> CreateAsync(IQueryable<T> source, int pageIndex, int pageSize, int? precomputedCount = null)
        {
            if (pageIndex < 1) pageIndex = 1;
            if (pageSize < 1) pageSize = 12;

            var count = precomputedCount ?? await source.CountAsync();
            var totalPages = count == 0 ? 1 : (int)Math.Ceiling(count / (double)pageSize);
            if (pageIndex > totalPages) pageIndex = totalPages;

            var items = count == 0
                ? new List<T>()
                : await source
                    .Skip((pageIndex - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

            return new PaginatedList<T>(items, count, pageIndex, pageSize);
        }

        /// <summary>
        /// Count + page keys from a lean query, then load full rows (with Includes) only for that page.
        /// Avoids expensive Join → Skip/Take patterns on large tables.
        /// </summary>
        public static async Task<PaginatedList<TEntity>> CreateByKeysAsync<TEntity, TKey>(
            IQueryable<TEntity> filteredOrdered,
            Expression<Func<TEntity, TKey>> keySelector,
            Func<List<TKey>, Task<List<TEntity>>> loadPageAsync,
            int pageIndex,
            int pageSize,
            int? precomputedCount = null)
            where TEntity : class
            where TKey : notnull
        {
            if (pageIndex < 1) pageIndex = 1;
            if (pageSize < 1) pageSize = 12;

            var count = precomputedCount ?? await filteredOrdered.CountAsync();
            var totalPages = count == 0 ? 1 : (int)Math.Ceiling(count / (double)pageSize);
            if (pageIndex > totalPages) pageIndex = totalPages;

            if (count == 0)
                return new PaginatedList<TEntity>(new List<TEntity>(), 0, pageIndex, pageSize);

            var keys = await filteredOrdered
                .Skip((pageIndex - 1) * pageSize)
                .Take(pageSize)
                .Select(keySelector)
                .ToListAsync();

            var loaded = await loadPageAsync(keys);
            var map = new Dictionary<TKey, TEntity>();
            var getKey = keySelector.Compile();
            foreach (var entity in loaded)
            {
                var key = getKey(entity);
                map[key] = entity;
            }

            var ordered = new List<TEntity>(keys.Count);
            foreach (var key in keys)
            {
                if (map.TryGetValue(key, out var entity))
                    ordered.Add(entity);
            }

            return new PaginatedList<TEntity>(ordered, count, pageIndex, pageSize);
        }
    }
}

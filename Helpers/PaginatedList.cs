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

        /// <summary>Cursor of the first row — use as <c>before</c> for the previous page (seek).</summary>
        public string? BeforeCursor { get; set; }

        /// <summary>Cursor of the last row — use as <c>after</c> for the next page (seek).</summary>
        public string? AfterCursor { get; set; }

        public bool HasPreviousPage => PageIndex > 1;
        public bool HasNextPage => PageIndex < TotalPages;

        public int StartItem => TotalCount == 0 ? 0 : ((PageIndex - 1) * PageSize) + 1;
        public int EndItem => Math.Min(PageIndex * PageSize, TotalCount);

        /// <summary>
        /// True when TotalCount was estimated for a cursor next/prev (no COUNT(*)).
        /// Pagination UI should hide absolute "last page" jumps while this is set.
        /// </summary>
        public bool IsApproximateCount { get; set; }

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

        /// <summary>
        /// Keyset (seek) pagination by DateTime? + tie-breaker key.
        /// Default order is descending; set <paramref name="ascending"/> for oldest-first lists.
        /// <paramref name="after"/> / <paramref name="before"/> avoid OFFSET; last page uses a reverse take.
        /// Mid-page jumps without cursors clamp to first/last (no deep OFFSET).
        /// <paramref name="countTask"/> is awaited on the same DbContext (not parallel) to stay thread-safe.
        /// </summary>
        public static async Task<PaginatedList<TEntity>> CreateByDateKeySeekAsync<TEntity, TKey>(
            IQueryable<TEntity> filtered,
            Expression<Func<TEntity, DateTime?>> dateSelector,
            Expression<Func<TEntity, TKey>> keySelector,
            Func<TKey, string> keyToString,
            Func<string, TKey> keyFromString,
            Func<List<TKey>, Task<List<TEntity>>> loadPageAsync,
            int pageIndex,
            int pageSize,
            int? precomputedCount,
            string? after,
            string? before,
            Func<TEntity, DateTime?> getDate,
            Func<TEntity, TKey> getKey,
            bool ascending = false,
            Task<int>? countTask = null,
            bool approximateWithoutCount = false)
            where TEntity : class
            where TKey : notnull
        {
            if (pageIndex < 1) pageIndex = 1;
            if (pageSize < 1) pageSize = 12;

            var hasCursor = !string.IsNullOrEmpty(after) || !string.IsNullOrEmpty(before);
            var approximate = false;
            int count;

            // Same DbContext: resolve COUNT before page keys (never parallel SQL).
            // Cursor next/prev may skip COUNT entirely when callers omit countTask.
            // approximateWithoutCount: first paint for expensive filters (e.g. anti-join) without COUNT(*).
            if (precomputedCount.HasValue)
            {
                count = precomputedCount.Value;
            }
            else if (countTask != null)
            {
                count = await countTask;
            }
            else if (hasCursor || approximateWithoutCount)
            {
                approximate = true;
                count = Math.Max(pageSize + 1, pageIndex * pageSize + 1);
            }
            else
            {
                count = await filtered.CountAsync();
            }

            var totalPages = count == 0 ? 1 : (int)Math.Ceiling(count / (double)pageSize);
            if (!approximate && pageIndex > totalPages) pageIndex = totalPages;

            if (count == 0 && !approximate)
                return new PaginatedList<TEntity>(new List<TEntity>(), 0, pageIndex, pageSize);

            // Without cursors, only first/last are O(1); clamp mid jumps to avoid OFFSET.
            if (!approximate && string.IsNullOrEmpty(after) && string.IsNullOrEmpty(before)
                && pageIndex > 1 && pageIndex < totalPages)
            {
                pageIndex = 1;
            }

            List<TKey> keys;

            if (!string.IsNullOrEmpty(after) && PageCursor.TryDecodeDateKey(after, out var afterDate, out var afterKeyRaw))
            {
                var afterKey = keyFromString(afterKeyRaw);
                if (ascending)
                {
                    keys = await ApplyDateKeyBefore(filtered, dateSelector, keySelector, afterDate, afterKey)
                        .OrderBy(dateSelector)
                        .ThenBy(keySelector)
                        .Take(pageSize)
                        .Select(keySelector)
                        .ToListAsync();
                }
                else
                {
                    keys = await ApplyDateKeyAfter(filtered, dateSelector, keySelector, afterDate, afterKey)
                        .OrderByDescending(dateSelector)
                        .ThenByDescending(keySelector)
                        .Take(pageSize)
                        .Select(keySelector)
                        .ToListAsync();
                }
            }
            else if (!string.IsNullOrEmpty(before) && PageCursor.TryDecodeDateKey(before, out var beforeDate, out var beforeKeyRaw))
            {
                var beforeKey = keyFromString(beforeKeyRaw);
                if (ascending)
                {
                    var reverseKeys = await ApplyDateKeyAfter(filtered, dateSelector, keySelector, beforeDate, beforeKey)
                        .OrderByDescending(dateSelector)
                        .ThenByDescending(keySelector)
                        .Take(pageSize)
                        .Select(keySelector)
                        .ToListAsync();
                    reverseKeys.Reverse();
                    keys = reverseKeys;
                }
                else
                {
                    var forwardKeys = await ApplyDateKeyBefore(filtered, dateSelector, keySelector, beforeDate, beforeKey)
                        .OrderBy(dateSelector)
                        .ThenBy(keySelector)
                        .Take(pageSize)
                        .Select(keySelector)
                        .ToListAsync();
                    forwardKeys.Reverse();
                    keys = forwardKeys;
                }
            }
            else if (!approximate && pageIndex >= totalPages && totalPages > 1)
            {
                var rem = count % pageSize;
                if (rem == 0) rem = pageSize;
                if (ascending)
                {
                    var reverseKeys = await filtered
                        .OrderByDescending(dateSelector)
                        .ThenByDescending(keySelector)
                        .Take(rem)
                        .Select(keySelector)
                        .ToListAsync();
                    reverseKeys.Reverse();
                    keys = reverseKeys;
                }
                else
                {
                    var forwardKeys = await filtered
                        .OrderBy(dateSelector)
                        .ThenBy(keySelector)
                        .Take(rem)
                        .Select(keySelector)
                        .ToListAsync();
                    forwardKeys.Reverse();
                    keys = forwardKeys;
                }
            }
            else if (ascending)
            {
                keys = await filtered
                    .OrderBy(dateSelector)
                    .ThenBy(keySelector)
                    .Take(pageSize)
                    .Select(keySelector)
                    .ToListAsync();
            }
            else
            {
                keys = await filtered
                    .OrderByDescending(dateSelector)
                    .ThenByDescending(keySelector)
                    .Take(pageSize)
                    .Select(keySelector)
                    .ToListAsync();
            }

            if (approximate)
            {
                if (keys.Count == 0)
                    count = Math.Max(0, (pageIndex - 1) * pageSize);
                else if (keys.Count < pageSize)
                    count = (pageIndex - 1) * pageSize + keys.Count;
                else
                    count = pageIndex * pageSize + 1;
            }

            var loaded = await loadPageAsync(keys);
            var map = new Dictionary<TKey, TEntity>();
            foreach (var entity in loaded)
                map[getKey(entity)] = entity;

            var ordered = new List<TEntity>(keys.Count);
            foreach (var key in keys)
            {
                if (map.TryGetValue(key, out var entity))
                    ordered.Add(entity);
            }

            var page = new PaginatedList<TEntity>(ordered, count, pageIndex, pageSize)
            {
                IsApproximateCount = approximate && keys.Count >= pageSize
            };
            if (ordered.Count > 0)
            {
                var first = ordered[0];
                var last = ordered[^1];
                page.BeforeCursor = PageCursor.Encode(getDate(first), keyToString(getKey(first)));
                page.AfterCursor = PageCursor.Encode(getDate(last), keyToString(getKey(last)));
            }

            return page;
        }

        /// <summary>Keyset pagination by a single comparable key descending (e.g. Document.Id).</summary>
        public static async Task<PaginatedList<TEntity>> CreateByKeySeekAsync<TEntity, TKey>(
            IQueryable<TEntity> filtered,
            Expression<Func<TEntity, TKey>> keySelector,
            Func<TKey, string> keyToString,
            Func<string, TKey> keyFromString,
            Func<List<TKey>, Task<List<TEntity>>> loadPageAsync,
            int pageIndex,
            int pageSize,
            int? precomputedCount,
            string? after,
            string? before,
            Func<TEntity, TKey> getKey,
            Task<int>? countTask = null)
            where TEntity : class
            where TKey : notnull, IComparable<TKey>
        {
            if (pageIndex < 1) pageIndex = 1;
            if (pageSize < 1) pageSize = 12;

            var hasCursor = !string.IsNullOrEmpty(after) || !string.IsNullOrEmpty(before);
            var approximate = false;
            int count;

            if (precomputedCount.HasValue)
            {
                count = precomputedCount.Value;
            }
            else if (countTask != null)
            {
                count = await countTask;
            }
            else if (hasCursor)
            {
                approximate = true;
                count = Math.Max(pageSize + 1, pageIndex * pageSize + 1);
            }
            else
            {
                count = await filtered.CountAsync();
            }

            var totalPages = count == 0 ? 1 : (int)Math.Ceiling(count / (double)pageSize);
            if (!approximate && pageIndex > totalPages) pageIndex = totalPages;

            if (count == 0 && !approximate)
                return new PaginatedList<TEntity>(new List<TEntity>(), 0, pageIndex, pageSize);

            if (!approximate && string.IsNullOrEmpty(after) && string.IsNullOrEmpty(before)
                && pageIndex > 1 && pageIndex < totalPages)
            {
                pageIndex = 1;
            }

            List<TKey> keys;

            if (!string.IsNullOrEmpty(after) && PageCursor.TryDecodeKey(after, out var afterKeyRaw))
            {
                var afterKey = keyFromString(afterKeyRaw);
                keys = await filtered
                    .Where(BuildKeyLessThan(keySelector, afterKey))
                    .OrderByDescending(keySelector)
                    .Take(pageSize)
                    .Select(keySelector)
                    .ToListAsync();
            }
            else if (!string.IsNullOrEmpty(before) && PageCursor.TryDecodeKey(before, out var beforeKeyRaw))
            {
                var beforeKey = keyFromString(beforeKeyRaw);
                var forwardKeys = await filtered
                    .Where(BuildKeyGreaterThan(keySelector, beforeKey))
                    .OrderBy(keySelector)
                    .Take(pageSize)
                    .Select(keySelector)
                    .ToListAsync();
                forwardKeys.Reverse();
                keys = forwardKeys;
            }
            else if (!approximate && pageIndex >= totalPages && totalPages > 1)
            {
                var rem = count % pageSize;
                if (rem == 0) rem = pageSize;
                var forwardKeys = await filtered
                    .OrderBy(keySelector)
                    .Take(rem)
                    .Select(keySelector)
                    .ToListAsync();
                forwardKeys.Reverse();
                keys = forwardKeys;
            }
            else
            {
                keys = await filtered
                    .OrderByDescending(keySelector)
                    .Take(pageSize)
                    .Select(keySelector)
                    .ToListAsync();
            }

            if (approximate)
            {
                if (keys.Count == 0)
                    count = Math.Max(0, (pageIndex - 1) * pageSize);
                else if (keys.Count < pageSize)
                    count = (pageIndex - 1) * pageSize + keys.Count;
                else
                    count = pageIndex * pageSize + 1;
            }

            var loaded = await loadPageAsync(keys);
            var map = new Dictionary<TKey, TEntity>();
            foreach (var entity in loaded)
                map[getKey(entity)] = entity;

            var ordered = new List<TEntity>(keys.Count);
            foreach (var key in keys)
            {
                if (map.TryGetValue(key, out var entity))
                    ordered.Add(entity);
            }

            var page = new PaginatedList<TEntity>(ordered, count, pageIndex, pageSize)
            {
                IsApproximateCount = approximate && keys.Count >= pageSize
            };
            if (ordered.Count > 0)
            {
                page.BeforeCursor = PageCursor.EncodeKey(keyToString(getKey(ordered[0])));
                page.AfterCursor = PageCursor.EncodeKey(keyToString(getKey(ordered[^1])));
            }

            return page;
        }

        private static IQueryable<TEntity> ApplyDateKeyAfter<TEntity, TKey>(
            IQueryable<TEntity> filtered,
            Expression<Func<TEntity, DateTime?>> dateSelector,
            Expression<Func<TEntity, TKey>> keySelector,
            DateTime afterDate,
            TKey afterKey)
            where TEntity : class
        {
            // (date < afterDate) OR (date == afterDate AND key < afterKey)
            var param = Expression.Parameter(typeof(TEntity), "e");
            var dateAccess = AsNonNullDate(ReplaceParameter(dateSelector.Body, dateSelector.Parameters[0], param));
            var keyAccess = ReplaceParameter(keySelector.Body, keySelector.Parameters[0], param);
            var afterDateConst = Expression.Constant(afterDate, typeof(DateTime));
            var afterKeyConst = Expression.Constant(afterKey, typeof(TKey));

            var dateLess = Expression.LessThan(dateAccess, afterDateConst);
            var dateEqual = Expression.Equal(dateAccess, afterDateConst);
            var keyLess = CompareLessThan(keyAccess, afterKeyConst);
            var body = Expression.OrElse(dateLess, Expression.AndAlso(dateEqual, keyLess));
            return filtered.Where(Expression.Lambda<Func<TEntity, bool>>(body, param));
        }

        private static IQueryable<TEntity> ApplyDateKeyBefore<TEntity, TKey>(
            IQueryable<TEntity> filtered,
            Expression<Func<TEntity, DateTime?>> dateSelector,
            Expression<Func<TEntity, TKey>> keySelector,
            DateTime beforeDate,
            TKey beforeKey)
            where TEntity : class
        {
            var param = Expression.Parameter(typeof(TEntity), "e");
            var dateAccess = AsNonNullDate(ReplaceParameter(dateSelector.Body, dateSelector.Parameters[0], param));
            var keyAccess = ReplaceParameter(keySelector.Body, keySelector.Parameters[0], param);
            var beforeDateConst = Expression.Constant(beforeDate, typeof(DateTime));
            var beforeKeyConst = Expression.Constant(beforeKey, typeof(TKey));

            var dateGreater = Expression.GreaterThan(dateAccess, beforeDateConst);
            var dateEqual = Expression.Equal(dateAccess, beforeDateConst);
            var keyGreater = CompareGreaterThan(keyAccess, beforeKeyConst);
            var body = Expression.OrElse(dateGreater, Expression.AndAlso(dateEqual, keyGreater));
            return filtered.Where(Expression.Lambda<Func<TEntity, bool>>(body, param));
        }

        private static Expression AsNonNullDate(Expression dateAccess)
        {
            if (dateAccess.Type == typeof(DateTime))
                return dateAccess;
            // DateTime? → DateTime (null sorts as MinValue, matching Encode)
            return Expression.Coalesce(dateAccess, Expression.Constant(DateTime.MinValue, typeof(DateTime)));
        }

        private static Expression CompareLessThan(Expression left, Expression right)
        {
            if (left.Type == typeof(string))
            {
                // CompareTo translates cleanly in EF Core → SQL string inequality
                var compareTo = typeof(string).GetMethod(nameof(string.CompareTo), new[] { typeof(string) })!;
                return Expression.LessThan(Expression.Call(left, compareTo, right), Expression.Constant(0));
            }

            return Expression.LessThan(left, right);
        }

        private static Expression CompareGreaterThan(Expression left, Expression right)
        {
            if (left.Type == typeof(string))
            {
                var compareTo = typeof(string).GetMethod(nameof(string.CompareTo), new[] { typeof(string) })!;
                return Expression.GreaterThan(Expression.Call(left, compareTo, right), Expression.Constant(0));
            }

            return Expression.GreaterThan(left, right);
        }

        private static Expression<Func<TEntity, bool>> BuildKeyLessThan<TEntity, TKey>(
            Expression<Func<TEntity, TKey>> keySelector,
            TKey value)
        {
            var param = keySelector.Parameters[0];
            var body = CompareLessThan(keySelector.Body, Expression.Constant(value, typeof(TKey)));
            return Expression.Lambda<Func<TEntity, bool>>(body, param);
        }

        private static Expression<Func<TEntity, bool>> BuildKeyGreaterThan<TEntity, TKey>(
            Expression<Func<TEntity, TKey>> keySelector,
            TKey value)
        {
            var param = keySelector.Parameters[0];
            var body = CompareGreaterThan(keySelector.Body, Expression.Constant(value, typeof(TKey)));
            return Expression.Lambda<Func<TEntity, bool>>(body, param);
        }

        private static Expression ReplaceParameter(Expression body, ParameterExpression from, ParameterExpression to)
            => new ReplaceParameterVisitor(from, to).Visit(body)!;

        private sealed class ReplaceParameterVisitor : ExpressionVisitor
        {
            private readonly ParameterExpression _from;
            private readonly ParameterExpression _to;

            public ReplaceParameterVisitor(ParameterExpression from, ParameterExpression to)
            {
                _from = from;
                _to = to;
            }

            protected override Expression VisitParameter(ParameterExpression node)
                => node == _from ? _to : base.VisitParameter(node);
        }
    }
}

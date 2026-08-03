using Microsoft.EntityFrameworkCore;

namespace CarShowroom.Helpers
{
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

        public static async Task<PaginatedList<T>> CreateAsync(IQueryable<T> source, int pageIndex, int pageSize)
        {
            if (pageIndex < 1) pageIndex = 1;
            if (pageSize < 1) pageSize = 12;

            var count = await source.CountAsync();
            var totalPages = count == 0 ? 1 : (int)Math.Ceiling(count / (double)pageSize);
            if (pageIndex > totalPages) pageIndex = totalPages;

            var items = await source
                .Skip((pageIndex - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return new PaginatedList<T>(items, count, pageIndex, pageSize);
        }
    }
}

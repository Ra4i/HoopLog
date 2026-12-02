namespace HoopLog.Services.Models
{
    // One page of a longer list, together with what the pager needs to render.
    public class PagedResult<T>
    {
        public PagedResult(IReadOnlyList<T> items, int page, int totalPages)
        {
            Items = items;
            Page = page;
            TotalPages = totalPages;
        }

        public IReadOnlyList<T> Items { get; }

        public int Page { get; }

        public int TotalPages { get; }
    }
}

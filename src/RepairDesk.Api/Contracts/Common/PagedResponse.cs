namespace RepairDesk.Api.Contracts.Common;

public class PagedResponse<T>
{
    public required IReadOnlyList<T> Items
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value, nameof(Items));

            field = [.. value];
        }
    }

    public required int Page
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value, nameof(Page));

            field = value;
        }
    }

    public required int PageSize
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value, nameof(PageSize));

            field = value;
        }
    }

    public required int TotalCount
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value, nameof(TotalCount));

            field = value;
        }
    }

    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);

    public bool HasPreviousPage => Page > 1;
    public bool HasNextPage => Page < TotalPages;
}

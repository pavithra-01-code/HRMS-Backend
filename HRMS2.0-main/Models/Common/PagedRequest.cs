namespace Hrms.Models.Common;

public class PagedRequest
{
    private const int MaxPageSize = 1000;
    private int _pageNumber = 1;
    private int _pageSize = 10;
    private string? _sortBy;
    private string? _searchTerm;

    public int PageNumber
    {
        get => _pageNumber;
        set => _pageNumber = value < 1 ? 1 : value;
    }

    public int PageSize
    {
        get => _pageSize;
        set => _pageSize = value > MaxPageSize ? MaxPageSize : value < 1 ? 1 : value;
    }

    public string? SortBy
    {
        get => _sortBy;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                _sortBy = null;
                return;
            }

            var token = value.Trim();
            _sortBy = token.Length <= 64 && token.All(ch => char.IsLetterOrDigit(ch) || ch is '_' or '.')
                ? token
                : null;
        }
    }

    public bool SortDescending { get; set; }

    public string? SearchTerm
    {
        get => _searchTerm;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                _searchTerm = null;
                return;
            }

            var token = value.Trim();
            _searchTerm = token.Length <= 200 ? token : token[..200];
        }
    }
}

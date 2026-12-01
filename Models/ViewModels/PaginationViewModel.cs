namespace QuanLyKhoKCN.Models.ViewModels;

public sealed record PaginationViewModel(int Page, int TotalPages, int TotalCount, int PageSize = 20);

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EquipmentDesk.Core.Data;
using EquipmentDesk.Core.Models;
using EquipmentDesk.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace EquipmentDesk.Wpf.ViewModels;

/// <summary>
/// Экран «Выдачи и возвраты»: список, оформление выдачи,
/// продление, возврат и история выбранной выдачи.
/// </summary>
public partial class LoansViewModel : ObservableObject
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private int _selectedLoanId;

    public LoansViewModel(IDbContextFactory<AppDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public ObservableCollection<LoanRow> Rows { get; } = new();
    public ObservableCollection<EquipmentListItem> AvailableItems { get; } = new();
    public ObservableCollection<Borrower> ActiveBorrowers { get; } = new();
    public ObservableCollection<EventRow> Events { get; } = new();

    [ObservableProperty] private string? _searchText;
    [ObservableProperty] private LoanStateFilter _filterState = LoanStateFilter.All;
    [ObservableProperty] private LoanRow? _selectedRow;
    [ObservableProperty] private string _status = "Готово";
    [ObservableProperty] private string _countsText = string.Empty;

    // Форма выдачи.
    [ObservableProperty] private EquipmentListItem? _issueItem;
    [ObservableProperty] private Borrower? _issueBorrower;
    [ObservableProperty] private DateTime? _issueDueDate = DateTime.Today.AddDays(7);
    [ObservableProperty] private string? _issueComment;

    // Форма продления и возврата.
    [ObservableProperty] private DateTime? _extendDueDate;
    [ObservableProperty] private bool _returnBroken;
    [ObservableProperty] private string? _returnComment;

    partial void OnSelectedRowChanged(LoanRow? value)
    {
        if (value is null)
        {
            _selectedLoanId = 0;
            Events.Clear();
            return;
        }

        _selectedLoanId = value.Id;
        ExtendDueDate = null;
        ReturnBroken = false;
        ReturnComment = null;
        _ = LoadEventsAsync(value.Id);
    }

    private async Task LoadEventsAsync(int loanId)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var service = new LoanService(db);

            var events = await service.GetEventsAsync(loanId);

            Events.Clear();
            foreach (var item in events)
                Events.Add(EventRow.From(item));
        }
        catch (Exception ex)
        {
            Status = $"Ошибка: {ex.Message}";
        }
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var loanService = new LoanService(db);
            var equipmentService = new EquipmentService(db);
            var borrowerService = new BorrowerService(db);

            var loans = await loanService.SearchAsync(new LoanFilter(SearchText, FilterState));

            Rows.Clear();
            foreach (var loan in loans)
                Rows.Add(LoanRow.From(loan));

            var counts = await loanService.GetCountsAsync();
            CountsText = $"Открытых: {counts.Open}, закрытых: {counts.Closed}, просроченных: {counts.Overdue}";

            var available = await equipmentService.SearchAsync(
                new EquipmentFilter(Availability: EquipmentAvailabilityFilter.Available));

            AvailableItems.Clear();
            foreach (var item in available)
                AvailableItems.Add(item);

            var borrowers = await borrowerService.GetAllAsync();

            ActiveBorrowers.Clear();
            foreach (var borrower in borrowers.Where(b => b.IsActive))
                ActiveBorrowers.Add(borrower);

            Status = $"Найдено выдач: {Rows.Count}";
        }
        catch (Exception ex)
        {
            Status = $"Ошибка: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task ResetFilterAsync()
    {
        SearchText = null;
        FilterState = LoanStateFilter.All;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task IssueAsync()
    {
        if (IssueItem is null)
        {
            Status = "Выберите оборудование";
            return;
        }

        if (IssueBorrower is null)
        {
            Status = "Выберите получателя";
            return;
        }

        if (IssueDueDate is null)
        {
            Status = "Укажите срок возврата";
            return;
        }

        try
        {
            // DatePicker даёт только дату. Считаем срок до конца выбранного дня.
            var dueAtUtc = IssueDueDate.Value.Date
                .AddHours(23)
                .AddMinutes(59)
                .ToUniversalTime();

            await using var db = await _dbFactory.CreateDbContextAsync();
            var service = new LoanService(db);

            var (ok, error) = await service.IssueAsync(
                IssueItem.Id,
                IssueBorrower.Id,
                dueAtUtc,
                IssueComment);

            if (!ok)
            {
                Status = error!;
                return;
            }

            IssueComment = null;
            await LoadAsync();
            Status = "Выдача оформлена";
        }
        catch (Exception ex)
        {
            Status = $"Ошибка: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task ExtendAsync()
    {
        if (_selectedLoanId == 0)
        {
            Status = "Выберите выдачу в таблице";
            return;
        }

        if (ExtendDueDate is null)
        {
            Status = "Укажите новый срок";
            return;
        }

        try
        {
            var newDueAtUtc = ExtendDueDate.Value.Date
                .AddHours(23)
                .AddMinutes(59)
                .ToUniversalTime();

            await using var db = await _dbFactory.CreateDbContextAsync();
            var service = new LoanService(db);

            var (ok, error) = await service.ExtendAsync(_selectedLoanId, newDueAtUtc);
            if (!ok)
            {
                Status = error!;
                return;
            }

            await LoadAsync();
            Status = "Срок продлён";
        }
        catch (Exception ex)
        {
            Status = $"Ошибка: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task ReturnAsync()
    {
        if (_selectedLoanId == 0)
        {
            Status = "Выберите выдачу в таблице";
            return;
        }

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var service = new LoanService(db);

            var (ok, error) = await service.ReturnAsync(
                _selectedLoanId,
                ReturnBroken,
                ReturnComment);

            if (!ok)
            {
                Status = error!;
                return;
            }

            ReturnBroken = false;
            ReturnComment = null;
            await LoadAsync();
            Status = "Возврат оформлен";
        }
        catch (Exception ex)
        {
            Status = $"Ошибка: {ex.Message}";
        }
    }
}

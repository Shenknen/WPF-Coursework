using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EquipmentDesk.Core.Data;
using EquipmentDesk.Core.Models;
using EquipmentDesk.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace EquipmentDesk.Wpf.ViewModels;

/// <summary>
/// Экран «Оборудование»: таблица с поиском, карточка и операции.
/// </summary>
public partial class EquipmentViewModel : ObservableObject
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private int _editingId;

    public EquipmentViewModel(IDbContextFactory<AppDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public ObservableCollection<EquipmentRow> Rows { get; } = new();
    public ObservableCollection<Category> Categories { get; } = new();

    [ObservableProperty] private string? _searchText;
    [ObservableProperty] private Category? _filterCategory;
    [ObservableProperty] private EquipmentAvailabilityFilter _filterAvailability = EquipmentAvailabilityFilter.All;
    [ObservableProperty] private EquipmentRow? _selectedRow;
    [ObservableProperty] private string _status = "Готово";

    // Поля карточки. Они отдельные, чтобы выбор строки не менял данные в таблице.
    [ObservableProperty] private string _formName = string.Empty;
    [ObservableProperty] private string _formInventoryNumber = string.Empty;
    [ObservableProperty] private string? _formSerialNumber;
    [ObservableProperty] private string _formStorageLocation = string.Empty;
    [ObservableProperty] private Category? _formCategory;
    [ObservableProperty] private EquipmentServiceState _formState = EquipmentServiceState.Operational;

    partial void OnSelectedRowChanged(EquipmentRow? value)
    {
        if (value is null)
            return;

        _ = LoadSelectedAsync(value.Id);
    }

    private async Task LoadSelectedAsync(int id)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var service = new EquipmentService(db);
            var item = await service.GetByIdAsync(id);

            if (item is null)
                return;

            _editingId = item.Id;
            FormName = item.Name;
            FormInventoryNumber = item.InventoryNumber;
            FormSerialNumber = item.SerialNumber;
            FormStorageLocation = item.StorageLocation;
            FormState = item.ServiceState;
            FormCategory = Categories.FirstOrDefault(c => c.Id == item.CategoryId);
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
            var categoryService = new CategoryService(db);
            var equipmentService = new EquipmentService(db);

            var filterCategoryId = FilterCategory?.Id;
            var formCategoryId = FormCategory?.Id;

            var categories = await categoryService.GetAllAsync();
            Categories.Clear();
            foreach (var category in categories)
                Categories.Add(category);

            FilterCategory = filterCategoryId is null
                ? null
                : Categories.FirstOrDefault(c => c.Id == filterCategoryId);

            FormCategory = formCategoryId is null
                ? null
                : Categories.FirstOrDefault(c => c.Id == formCategoryId);

            var items = await equipmentService.SearchAsync(
                new EquipmentFilter(SearchText, FilterCategory?.Id, FilterAvailability));

            Rows.Clear();
            foreach (var item in items)
                Rows.Add(EquipmentRow.From(item));

            Status = $"Найдено: {Rows.Count}";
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
        FilterCategory = null;
        FilterAvailability = EquipmentAvailabilityFilter.All;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        if (FormCategory is null)
        {
            Status = "Выберите категорию";
            return;
        }

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var service = new EquipmentService(db);

            var item = new EquipmentItem
            {
                CategoryId = FormCategory.Id,
                InventoryNumber = FormInventoryNumber,
                Name = FormName,
                SerialNumber = FormSerialNumber,
                StorageLocation = FormStorageLocation
            };

            var (ok, error) = await service.AddAsync(item);
            if (!ok)
            {
                Status = error!;
                return;
            }

            ClearForm();
            await LoadAsync();
            Status = "Оборудование добавлено";
        }
        catch (Exception ex)
        {
            Status = $"Ошибка: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task UpdateAsync()
    {
        if (_editingId == 0)
        {
            Status = "Выберите оборудование в таблице";
            return;
        }

        if (FormCategory is null)
        {
            Status = "Выберите категорию";
            return;
        }

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var service = new EquipmentService(db);

            var (ok, error) = await service.UpdateAsync(
                _editingId,
                FormCategory.Id,
                FormInventoryNumber,
                FormName,
                FormSerialNumber,
                FormStorageLocation);

            if (!ok)
            {
                Status = error!;
                return;
            }

            await LoadAsync();
            Status = "Изменения сохранены";
        }
        catch (Exception ex)
        {
            Status = $"Ошибка: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task ChangeStateAsync()
    {
        if (_editingId == 0)
        {
            Status = "Выберите оборудование в таблице";
            return;
        }

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var service = new EquipmentService(db);

            var (ok, error) = await service.ChangeStateAsync(_editingId, FormState);
            if (!ok)
            {
                Status = error!;
                return;
            }

            await LoadAsync();
            Status = "Состояние изменено";
        }
        catch (Exception ex)
        {
            Status = $"Ошибка: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (_editingId == 0)
        {
            Status = "Выберите оборудование в таблице";
            return;
        }

        var answer = MessageBox.Show(
            "Удалить выбранное оборудование?",
            "Подтверждение",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (answer != MessageBoxResult.Yes)
            return;

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var service = new EquipmentService(db);

            var (ok, error) = await service.DeleteAsync(_editingId);
            if (!ok)
            {
                Status = error!;
                return;
            }

            ClearForm();
            await LoadAsync();
            Status = "Оборудование удалено";
        }
        catch (Exception ex)
        {
            Status = $"Ошибка: {ex.Message}";
        }
    }

    [RelayCommand]
    private void ClearForm()
    {
        _editingId = 0;
        FormName = string.Empty;
        FormInventoryNumber = string.Empty;
        FormSerialNumber = null;
        FormStorageLocation = string.Empty;
        FormCategory = null;
        FormState = EquipmentServiceState.Operational;
        SelectedRow = null;
        Status = "Форма очищена";
    }
}

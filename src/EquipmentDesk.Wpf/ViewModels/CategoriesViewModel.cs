using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EquipmentDesk.Core.Data;
using EquipmentDesk.Core.Models;
using EquipmentDesk.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace EquipmentDesk.Wpf.ViewModels;

/// <summary>Экран «Категории»: список и переименование.</summary>
public partial class CategoriesViewModel : ObservableObject
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private int _editingId;

    public CategoriesViewModel(IDbContextFactory<AppDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public ObservableCollection<Category> Rows { get; } = new();

    [ObservableProperty] private Category? _selectedCategory;
    [ObservableProperty] private string _status = "Готово";
    [ObservableProperty] private string _formName = string.Empty;

    partial void OnSelectedCategoryChanged(Category? value)
    {
        if (value is null)
            return;

        _editingId = value.Id;
        FormName = value.Name;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var service = new CategoryService(db);
            var categories = await service.GetAllAsync();

            Rows.Clear();
            foreach (var category in categories)
                Rows.Add(category);

            Status = $"Категорий: {Rows.Count}";
        }
        catch (Exception ex)
        {
            Status = $"Ошибка: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var service = new CategoryService(db);

            var (ok, error) = await service.AddAsync(FormName);
            if (!ok)
            {
                Status = error!;
                return;
            }

            ClearForm();
            await LoadAsync();
            Status = "Категория добавлена";
        }
        catch (Exception ex)
        {
            Status = $"Ошибка: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task RenameAsync()
    {
        if (_editingId == 0)
        {
            Status = "Выберите категорию в таблице";
            return;
        }

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var service = new CategoryService(db);

            var (ok, error) = await service.RenameAsync(_editingId, FormName);
            if (!ok)
            {
                Status = error!;
                return;
            }

            await LoadAsync();
            Status = "Категория переименована";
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
            Status = "Выберите категорию в таблице";
            return;
        }

        var answer = MessageBox.Show(
            "Удалить выбранную категорию?",
            "Подтверждение",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (answer != MessageBoxResult.Yes)
            return;

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var service = new CategoryService(db);

            var (ok, error) = await service.DeleteAsync(_editingId);
            if (!ok)
            {
                Status = error!;
                return;
            }

            ClearForm();
            await LoadAsync();
            Status = "Категория удалена";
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
        SelectedCategory = null;
        Status = "Форма очищена";
    }
}

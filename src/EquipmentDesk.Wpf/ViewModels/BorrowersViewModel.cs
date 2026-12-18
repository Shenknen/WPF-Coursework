using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EquipmentDesk.Core.Data;
using EquipmentDesk.Core.Models;
using EquipmentDesk.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace EquipmentDesk.Wpf.ViewModels;

/// <summary>Экран «Получатели»: список и форма.</summary>
public partial class BorrowersViewModel : ObservableObject
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private int _editingId;

    public BorrowersViewModel(IDbContextFactory<AppDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public ObservableCollection<Borrower> Rows { get; } = new();

    [ObservableProperty] private Borrower? _selectedBorrower;
    [ObservableProperty] private string _status = "Готово";
    [ObservableProperty] private string _formFullName = string.Empty;
    [ObservableProperty] private string _formGroup = string.Empty;
    [ObservableProperty] private string _formContact = string.Empty;
    [ObservableProperty] private bool _formIsActive = true;

    partial void OnSelectedBorrowerChanged(Borrower? value)
    {
        if (value is null)
            return;

        _editingId = value.Id;
        FormFullName = value.FullName;
        FormGroup = value.GroupOrDepartment;
        FormContact = value.Contact;
        FormIsActive = value.IsActive;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var service = new BorrowerService(db);
            var borrowers = await service.GetAllAsync();

            Rows.Clear();
            foreach (var borrower in borrowers)
                Rows.Add(borrower);

            Status = $"Получателей: {Rows.Count}";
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
            var service = new BorrowerService(db);

            var borrower = new Borrower
            {
                FullName = FormFullName,
                GroupOrDepartment = FormGroup,
                Contact = FormContact
            };

            var (ok, error) = await service.AddAsync(borrower);
            if (!ok)
            {
                Status = error!;
                return;
            }

            ClearForm();
            await LoadAsync();
            Status = "Получатель добавлен";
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
            Status = "Выберите получателя в таблице";
            return;
        }

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var service = new BorrowerService(db);

            var (ok, error) = await service.UpdateAsync(
                _editingId,
                FormFullName,
                FormGroup,
                FormContact,
                FormIsActive);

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
    private async Task DeleteAsync()
    {
        if (_editingId == 0)
        {
            Status = "Выберите получателя в таблице";
            return;
        }

        var answer = MessageBox.Show(
            "Удалить выбранного получателя?",
            "Подтверждение",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (answer != MessageBoxResult.Yes)
            return;

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var service = new BorrowerService(db);

            var (ok, error) = await service.DeleteAsync(_editingId);
            if (!ok)
            {
                Status = error!;
                return;
            }

            ClearForm();
            await LoadAsync();
            Status = "Получатель удалён";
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
        FormFullName = string.Empty;
        FormGroup = string.Empty;
        FormContact = string.Empty;
        FormIsActive = true;
        SelectedBorrower = null;
        Status = "Форма очищена";
    }
}

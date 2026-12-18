using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EquipmentDesk.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace EquipmentDesk.Wpf.ViewModels;

/// <summary>
/// Главное окно. Хранит четыре экрана и общую кнопку обновления.
/// </summary>
public partial class MainViewModel : ObservableObject
{
    public MainViewModel(IDbContextFactory<AppDbContext> dbFactory)
    {
        Equipment = new EquipmentViewModel(dbFactory);
        Loans = new LoansViewModel(dbFactory);
        Borrowers = new BorrowersViewModel(dbFactory);
        Categories = new CategoriesViewModel(dbFactory);

        _ = RefreshAllAsync();
    }

    public EquipmentViewModel Equipment { get; }
    public LoansViewModel Loans { get; }
    public BorrowersViewModel Borrowers { get; }
    public CategoriesViewModel Categories { get; }

    public string DatabasePath => AppPaths.DatabasePath;

    [ObservableProperty] private string _status = "Загрузка…";

    [RelayCommand]
    private async Task RefreshAllAsync()
    {
        Status = "Обновление…";

        await Categories.LoadAsync();
        await Borrowers.LoadAsync();
        await Equipment.LoadAsync();
        await Loans.LoadAsync();

        Status = "Данные обновлены";
    }
}

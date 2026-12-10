using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using EskipazarWpfStarter.Models;
using EskipazarWpfStarter.Services;

namespace EskipazarWpfStarter;

public partial class ReferenceDataWindow : Window
{
    private readonly ReferenceDataStore _store = new();
    private readonly ReferenceEntityType _entityType;
    private readonly bool _selectionMode;
    private readonly ObservableCollection<ReferenceEntity> _records = new();

    public ReferenceEntity? SelectedRecord { get; private set; }

    public ReferenceDataWindow(ReferenceEntityType entityType, bool selectionMode = false)
    {
        InitializeComponent();
        _entityType = entityType;
        _selectionMode = selectionMode;
        if (_selectionMode) SelectButton.Visibility = Visibility.Visible;
        RecordsGrid.ItemsSource = _records;
        ConfigurePage();
        LoadRecords();
    }

    private void ConfigurePage()
    {
        (PageTitle.Text, PageSubtitle.Text, SearchBox.ToolTip) = _entityType switch
        {
            ReferenceEntityType.Institution => ("Kurum Rehberi", "Muhatap kurumların iletişim ve yetkili bilgilerini yönetin.", "Kurum adı, tür, ilçe, telefon veya e-posta ile ara"),
            ReferenceEntityType.Personnel => ("Personel Yönetimi", "Personel, görev, birim ve işlem yetkisi bilgilerini yönetin.", "Ad soyad, unvan, birim, telefon veya e-posta ile ara"),
            _ => ("Yazışma Şablonları", "Tekrar kullanılan resmî yazı taslaklarını yönetin.", "Şablon adı, kategori veya metin içinde ara")
        };

        var columns = RecordsGrid.Columns;
        if (_entityType == ReferenceEntityType.Institution)
        {
            ((DataGridTextColumn)columns[2]).Header = "İl / İlçe";
            ((DataGridTextColumn)columns[3]).Header = "Telefon";
            ((DataGridTextColumn)columns[4]).Header = "E-posta";
        }
        else if (_entityType == ReferenceEntityType.Personnel)
        {
            ((DataGridTextColumn)columns[2]).Header = "Birim";
            ((DataGridTextColumn)columns[3]).Header = "Telefon";
            ((DataGridTextColumn)columns[4]).Header = "E-posta";
        }
        else
        {
            ((DataGridTextColumn)columns[2]).Header = "Açıklama";
            ((DataGridTextColumn)columns[3]).Header = "Varsayılan konu";
            ((DataGridTextColumn)columns[4]).Header = "Metin";
        }
    }

    private void LoadRecords()
    {
        try
        {
            var list = _store.Load(_entityType, SearchBox.Text, ShowInactiveCheck.IsChecked == true);
            _records.Clear();
            foreach (var record in list) _records.Add(record);
            CountText.Text = $"{_records.Count} kayıt gösteriliyor • Toplam aktif: {_store.Count(_entityType)}";
            StatusText.Text = "Veriler yerel SQLite veritabanından yüklendi.";
            UpdateToggleButton();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Kayıtlar yüklenemedi: {ex.Message}", "Veri erişimi", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void UpdateToggleButton()
    {
        if (RecordsGrid.SelectedItem is ReferenceEntity selected)
            ToggleActiveButton.Content = selected.IsActive ? "Pasifleştir" : "Yeniden Etkinleştir";
        else
            ToggleActiveButton.Content = "Pasifleştir";
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (IsInitialized) LoadRecords();
    }

    private void ShowInactiveCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (IsInitialized) LoadRecords();
    }

    private void RecordsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateToggleButton();

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var editor = new ReferenceRecordEditorWindow(_entityType) { Owner = this };
        if (editor.ShowDialog() != true || editor.Result is null) return;
        try
        {
            _store.Save(editor.Result);
            LoadRecords();
            StatusText.Text = "Yeni kayıt kaydedildi.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Kayıt yapılamadı", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (RecordsGrid.SelectedItem is not ReferenceEntity selected)
        {
            MessageBox.Show("Düzenlemek için önce listeden bir kayıt seçin.", "Kayıt seçimi", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var editor = new ReferenceRecordEditorWindow(_entityType, selected) { Owner = this };
        if (editor.ShowDialog() != true || editor.Result is null) return;
        try
        {
            _store.Save(editor.Result);
            LoadRecords();
            StatusText.Text = "Kayıt güncellendi.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Güncelleme yapılamadı", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ToggleActive_Click(object sender, RoutedEventArgs e)
    {
        if (RecordsGrid.SelectedItem is not ReferenceEntity selected)
        {
            MessageBox.Show("İşlem için önce bir kayıt seçin.", "Kayıt seçimi", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var nextState = !selected.IsActive;
        var message = nextState
            ? $"'{selected.Name}' kaydı yeniden etkinleştirilsin mi?"
            : $"'{selected.Name}' kaydı pasifleştirilsin mi? Kayıt kalıcı olarak silinmeyecek.";
        if (MessageBox.Show(message, "Kayıt durumu", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            _store.SetActive(selected.Id, nextState);
            LoadRecords();
            StatusText.Text = nextState ? "Kayıt etkinleştirildi." : "Kayıt pasifleştirildi; geçmişi korundu.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "İşlem yapılamadı", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => LoadRecords();

    private void Select_Click(object sender, RoutedEventArgs e)
    {
        if (!_selectionMode) return;
        if (RecordsGrid.SelectedItem is not ReferenceEntity selected)
        {
            MessageBox.Show("Seçmek için listeden bir kayıt seçin.", "Kayıt seçimi", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!selected.IsActive)
        {
            MessageBox.Show("Pasif kayıt seçilemez.", "Kayıt durumu", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        SelectedRecord = selected;
        DialogResult = true;
    }
}

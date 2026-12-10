using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using EskipazarWpfStarter.Models;
using EskipazarWpfStarter.Services;

namespace EskipazarWpfStarter;

public partial class WorkflowWindow : Window
{
    private readonly WorkflowStore _workflowStore = new();
    private readonly ReferenceDataStore _referenceStore = new();
    private readonly ObservableCollection<WorkflowDocumentItem> _documents = new();
    private readonly ObservableCollection<WorkflowActionRecord> _history = new();
    private List<ReferenceEntity> _personnel = new();
    private WorkflowDocumentItem? _selected;
    private bool _loading;

    public WorkflowWindow()
    {
        InitializeComponent();
        DocumentsGrid.ItemsSource = _documents;
        HistoryGrid.ItemsSource = _history;
        PersonnelCombo.ItemsSource = _personnel;
        ActorBox.Text = Environment.UserName;
        _personnel = _referenceStore.Load(ReferenceEntityType.Personnel);
        PersonnelCombo.ItemsSource = _personnel;
        DirectionCombo.SelectedIndex = 0;
        ConfigureActions();
        RefreshDocuments();
    }

    private string CurrentDirection => DirectionCombo.SelectedIndex == 1 ? "OUT" : "IN";

    private void ConfigureActions()
    {
        var choices = CurrentDirection == "IN"
            ? new[] { "Havale Et", "İşleme Al", "Cevap Hazırlandı", "Tamamla", "İade Et", "Arşivle", "Not Ekle" }
            : new[] { "Parafa Gönder", "Parafla", "Müdür İncelemesine Gönder", "Onayı Kaydet", "Gönderildi İşaretle", "İade Et", "Arşivle", "Not Ekle" };
        ActionCombo.ItemsSource = choices;
        ActionCombo.SelectedIndex = 0;
        PersonnelCombo.SelectedItem = null;
        DueDatePicker.SelectedDate = null;
    }

    private void RefreshDocuments(Guid? selectId = null)
    {
        try
        {
            _loading = true;
            _documents.Clear();
            foreach (var item in _workflowStore.LoadDocuments(CurrentDirection, SearchBox.Text)) _documents.Add(item);
            CountText.Text = $"{_documents.Count} kayıt gösteriliyor";
            var allIncoming = _workflowStore.LoadDocuments("IN");
            var allOutgoing = _workflowStore.LoadDocuments("OUT");
            var pendingCount = allIncoming.Count(x => x.Status is not ("İşlem Tamamlandı" or "Arşivlendi"))
                + allOutgoing.Count(x => x.Status is not ("Gönderildi" or "Arşivlendi"));
            PendingCountText.Text = pendingCount.ToString();
            SentCountText.Text = allOutgoing.Count(x => x.Status is "Gönderildi" or "Arşivlendi").ToString();
            _selected = selectId.HasValue ? _documents.FirstOrDefault(x => x.Id == selectId.Value) : null;
            DocumentsGrid.SelectedItem = _selected;
            if (_selected is null)
            {
                ClearSelection();
                if (_documents.Count > 0)
                {
                    DocumentsGrid.SelectedIndex = 0;
                    _selected = DocumentsGrid.SelectedItem as WorkflowDocumentItem;
                    if (_selected is not null) ShowSelected(_selected);
                }
            }
            else ShowSelected(_selected);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Evrak listesi yüklenemedi: {ex.Message}", "İş akışı", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally { _loading = false; }
    }

    private void ClearSelection()
    {
        _selected = null;
        SelectedNumberText.Text = "Henüz evrak seçilmedi";
        SelectedSubjectText.Text = "Soldaki listeden bir evrak seçin.";
        SelectedStatusText.Text = "Durum: —";
        _history.Clear();
        PersonnelCombo.SelectedItem = null;
        DueDatePicker.SelectedDate = null;
        NotesBox.Clear();
        StatusMessage.Text = string.Empty;
    }

    private void ShowSelected(WorkflowDocumentItem item)
    {
        _selected = item;
        SelectedNumberText.Text = $"{item.DirectionText} • {item.RegistrationNumber}";
        SelectedSubjectText.Text = item.Subject;
        SelectedStatusText.Text = $"Durum: {item.Status}\nSorumlu: {item.ResponsiblePerson}";
        LoadHistory();
        PersonnelCombo.SelectedItem = null;
        DueDatePicker.SelectedDate = null;
        NotesBox.Clear();
        StatusMessage.Text = "Evrak seçildi. Uygun işlem türünü belirleyin.";
    }

    private void LoadHistory()
    {
        _history.Clear();
        if (_selected is null) return;
        foreach (var record in _workflowStore.GetHistory(_selected.Direction, _selected.Id)) _history.Add(record);
    }

    private void DirectionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsInitialized || DirectionCombo.SelectedIndex < 0) return;
        ConfigureActions();
        RefreshDocuments();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (IsInitialized && !_loading) RefreshDocuments();
    }

    private void DocumentsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading && DocumentsGrid.SelectedItem is WorkflowDocumentItem item) ShowSelected(item);
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => RefreshDocuments(_selected?.Id);
    private void RefreshHistory_Click(object sender, RoutedEventArgs e) => LoadHistory();

    private void ApplyAction_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            MessageBox.Show("Önce listeden bir evrak seçin.", "İş akışı", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (ActionCombo.SelectedItem is not string action)
        {
            MessageBox.Show("Yapılacak işlemi seçin.", "İş akışı", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (action is "İade Et" && string.IsNullOrWhiteSpace(NotesBox.Text))
        {
            MessageBox.Show("İade işlemi için gerekçe yazılmalıdır.", "İade gerekçesi", MessageBoxButton.OK, MessageBoxImage.Warning);
            NotesBox.Focus();
            return;
        }

        var warning = action is "Onayı Kaydet" or "Gönderildi İşaretle"
            ? "Bu işlem sistemde kurum içi iş akışı kaydı oluşturur. Elektronik imza işlemi değildir. Devam edilsin mi?"
            : "Seçilen işlem evrakın durumunu değiştirebilir. Devam edilsin mi?";
        if (MessageBox.Show(warning, "İşlem onayı", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        try
        {
            var newStatus = _workflowStore.ApplyAction(CurrentDirection, _selected.Id, action,
                PersonnelCombo.SelectedItem as ReferenceEntity, ActorBox.Text, NotesBox.Text, DueDatePicker.SelectedDate);
            var selectedId = _selected.Id;
            StatusMessage.Text = $"'{action}' işlemi kaydedildi. Yeni durum: {newStatus}";
            RefreshDocuments(selectedId);
            LoadHistory();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "İşlem kaydedilemedi", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}

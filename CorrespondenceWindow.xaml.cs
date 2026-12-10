using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using EskipazarWpfStarter.Models;
using EskipazarWpfStarter.Services;

namespace EskipazarWpfStarter;

public partial class CorrespondenceWindow : Window
{
    private readonly CorrespondenceStore _store = new();
    private readonly ReferenceDataStore _referenceStore = new();
    private List<ReferenceEntity> _institutions = new();
    private List<ReferenceEntity> _personnel = new();
    private List<IncomingCorrespondence> _incoming = new();
    private List<OutgoingCorrespondence> _outgoing = new();
    private IncomingCorrespondence _currentIncoming = new();
    private OutgoingCorrespondence _currentOutgoing = new();
    private bool _loadingIncoming;
    private bool _loadingOutgoing;

    private static readonly string[] IncomingStatuses =
    {
        "Kayıt Yapıldı", "Havale Bekliyor", "Personele Havale Edildi", "İşlem Yapılıyor",
        "Cevap Hazırlandı", "İşlem Tamamlandı", "İade Edildi", "Arşivlendi"
    };

    private static readonly string[] OutgoingStatuses =
    {
        "Taslak", "Paraf Bekliyor", "Kontrolde", "Makam Onayında", "İmzalandı", "İade Edildi", "Gönderildi", "Arşivlendi"
    };

    public CorrespondenceWindow()
    {
        InitializeComponent();
        LoadReferenceLists();
        IncomingStatusCombo.ItemsSource = IncomingStatuses;
        OutgoingStatusCombo.ItemsSource = OutgoingStatuses;
        OutgoingShipmentMethodCombo.ItemsSource = new[] { "Elden", "Posta", "KEP", "EBYS", "E-posta", "Diğer" };
        RefreshIncoming();
        RefreshOutgoing();
        NewIncoming_Click(this, new RoutedEventArgs());
        NewOutgoing_Click(this, new RoutedEventArgs());
    }

    private void Workflow_Click(object sender, RoutedEventArgs e)
    {
        var window = new WorkflowWindow { Owner = this };
        window.ShowDialog();
        RefreshIncoming(_currentIncoming.Id);
        RefreshOutgoing(_currentOutgoing.Id);
    }

    private void LoadReferenceLists()
    {
        _institutions = _referenceStore.Load(ReferenceEntityType.Institution, includeInactive: true);
        _personnel = _referenceStore.Load(ReferenceEntityType.Personnel, includeInactive: true);
        IncomingInstitutionCombo.ItemsSource = _institutions;
        OutgoingInstitutionCombo.ItemsSource = _institutions;
        IncomingPersonnelCombo.ItemsSource = _personnel;
        OutgoingPersonnelCombo.ItemsSource = _personnel;
    }

    private void RefreshIncoming(Guid? selectId = null)
    {
        _incoming = _store.LoadIncoming(IncomingSearchBox?.Text ?? string.Empty);
        _loadingIncoming = true;
        IncomingGrid.ItemsSource = _incoming;
        IncomingCountText.Text = $"{_store.LoadIncoming().Count} kayıt";
        OutgoingRelationCombo.ItemsSource = _store.LoadIncoming();
        if (selectId.HasValue)
        {
            var selected = _incoming.FirstOrDefault(x => x.Id == selectId.Value);
            IncomingGrid.SelectedItem = selected;
            if (selected is not null) LoadIncomingForm(selected);
        }
        _loadingIncoming = false;
    }

    private void RefreshOutgoing(Guid? selectId = null)
    {
        _outgoing = _store.LoadOutgoing(OutgoingSearchBox?.Text ?? string.Empty);
        _loadingOutgoing = true;
        OutgoingGrid.ItemsSource = _outgoing;
        OutgoingCountText.Text = $"{_store.LoadOutgoing().Count} kayıt";
        if (selectId.HasValue)
        {
            var selected = _outgoing.FirstOrDefault(x => x.Id == selectId.Value);
            OutgoingGrid.SelectedItem = selected;
            if (selected is not null) LoadOutgoingForm(selected);
        }
        _loadingOutgoing = false;
        OutgoingRelationCombo.ItemsSource = _store.LoadIncoming();
        if (_currentOutgoing.RelatedIncomingId.HasValue)
            OutgoingRelationCombo.SelectedValue = _currentOutgoing.RelatedIncomingId.Value;
    }

    private void IncomingSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (IncomingGrid is not null) RefreshIncoming();
    }

    private void OutgoingSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (OutgoingGrid is not null) RefreshOutgoing();
    }

    private void IncomingGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loadingIncoming && IncomingGrid.SelectedItem is IncomingCorrespondence item)
            LoadIncomingForm(item);
    }

    private void OutgoingGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loadingOutgoing && OutgoingGrid.SelectedItem is OutgoingCorrespondence item)
            LoadOutgoingForm(item);
    }

    private void NewIncoming_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_currentIncoming.RegistrationNumber))
            foreach (var oldAttachment in _currentIncoming.Attachments) CorrespondenceStore.DeleteAttachmentFile(oldAttachment);
        _currentIncoming = new IncomingCorrespondence();
        _loadingIncoming = true;
        IncomingGrid.SelectedItem = null;
        IncomingNumberBox.Text = "Kaydetme sırasında otomatik oluşturulur";
        IncomingDatePicker.SelectedDate = DateTime.Today;
        IncomingExternalDatePicker.SelectedDate = null;
        IncomingInstitutionCombo.SelectedItem = null;
        IncomingExternalNumberBox.Text = string.Empty;
        IncomingSubjectBox.Text = string.Empty;
        IncomingPersonnelCombo.SelectedItem = null;
        IncomingStatusCombo.SelectedItem = "Kayıt Yapıldı";
        IncomingSummaryBox.Text = string.Empty;
        IncomingNotesBox.Text = string.Empty;
        IncomingAttachmentsList.ItemsSource = _currentIncoming.Attachments;
        IncomingStatusMessage.Text = "Yeni gelen evrak kaydı hazır. Kayıt numarası kaydederken üretilecek.";
        _loadingIncoming = false;
    }

    private void LoadIncomingForm(IncomingCorrespondence item)
    {
        _currentIncoming = item;
        _loadingIncoming = true;
        IncomingNumberBox.Text = item.RegistrationNumber;
        IncomingDatePicker.SelectedDate = item.ReceivedDate;
        IncomingExternalDatePicker.SelectedDate = item.ExternalDate;
        IncomingInstitutionCombo.SelectedValue = item.SenderInstitutionId;
        IncomingExternalNumberBox.Text = item.ExternalNumber;
        IncomingSubjectBox.Text = item.Subject;
        IncomingPersonnelCombo.SelectedValue = item.AssignedPersonnelId;
        IncomingStatusCombo.SelectedItem = item.Status;
        IncomingSummaryBox.Text = item.Summary;
        IncomingNotesBox.Text = item.Notes;
        IncomingAttachmentsList.ItemsSource = item.Attachments;
        IncomingStatusMessage.Text = $"{item.RegistrationNumber} kaydı düzenleniyor. Oluşturulma: {item.CreatedAt:dd.MM.yyyy HH:mm}";
        _loadingIncoming = false;
    }

    private void SaveIncoming_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var institution = IncomingInstitutionCombo.SelectedItem as ReferenceEntity;
            var personnel = IncomingPersonnelCombo.SelectedItem as ReferenceEntity;
            _currentIncoming.ReceivedDate = IncomingDatePicker.SelectedDate ?? DateTime.Today;
            _currentIncoming.SenderInstitutionId = institution?.Id;
            _currentIncoming.SenderInstitutionSnapshot = institution?.Name ?? string.Empty;
            _currentIncoming.ExternalNumber = IncomingExternalNumberBox.Text.Trim();
            _currentIncoming.ExternalDate = IncomingExternalDatePicker.SelectedDate;
            _currentIncoming.Subject = IncomingSubjectBox.Text.Trim();
            _currentIncoming.AssignedPersonnelId = personnel?.Id;
            _currentIncoming.AssignedPersonnelSnapshot = FormatPersonnel(personnel);
            _currentIncoming.Status = IncomingStatusCombo.SelectedItem?.ToString() ?? "Kayıt Yapıldı";
            _currentIncoming.Summary = IncomingSummaryBox.Text.Trim();
            _currentIncoming.Notes = IncomingNotesBox.Text.Trim();
            _store.SaveIncoming(_currentIncoming);
            RefreshIncoming(_currentIncoming.Id);
            IncomingStatusMessage.Text = $"Gelen evrak kaydedildi: {_currentIncoming.RegistrationNumber}";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Gelen evrak kaydedilemedi.\n{ex.Message}", "Kayıt hatası", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ArchiveIncoming_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_currentIncoming.RegistrationNumber))
        {
            MessageBox.Show("Arşivlemek için önce gelen evrakı kaydedin.", "Arşiv", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        IncomingStatusCombo.SelectedItem = "Arşivlendi";
        SaveIncoming_Click(sender, e);
    }

    private void CreateReply_Click(object sender, RoutedEventArgs e)
    {
        var incoming = IncomingGrid.SelectedItem as IncomingCorrespondence ??
                       (!string.IsNullOrWhiteSpace(_currentIncoming.RegistrationNumber) ? _currentIncoming : null);
        if (incoming is null)
        {
            MessageBox.Show("Cevap yazısı oluşturmak için önce kaydedilmiş bir gelen evrak seçin.", "Cevap yazısı", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var template = _referenceStore.Load(ReferenceEntityType.LetterTemplate)
            .FirstOrDefault(x => x.Name.Contains("Cevap", StringComparison.CurrentCultureIgnoreCase));
        var body = template?.Info3;
        if (string.IsNullOrWhiteSpace(body))
            body = "{{Recipient}}\n\nİlgi: {{IncomingDate}} tarihli ve {{IncomingNumber}} sayılı yazınız.\n\nİlgi yazınızda belirtilen hususlar incelenmiştir.\n\nBilgilerinize arz ederim.";
        body = body.Replace("{{Recipient}}", incoming.SenderInstitutionSnapshot, StringComparison.OrdinalIgnoreCase)
                   .Replace("{{IncomingDate}}", incoming.ExternalDate?.ToString("dd.MM.yyyy") ?? "tarihsiz", StringComparison.OrdinalIgnoreCase)
                   .Replace("{{IncomingNumber}}", incoming.ExternalNumber, StringComparison.OrdinalIgnoreCase)
                   .Replace("{{Subject}}", incoming.Subject, StringComparison.OrdinalIgnoreCase)
                   .Replace("{{BodyText}}", "İlgi yazınızda belirtilen hususlar değerlendirilmiştir.\n\n[Yanıt metnini buraya yazınız.]", StringComparison.OrdinalIgnoreCase);

        _currentOutgoing = new OutgoingCorrespondence
        {
            DocumentDate = DateTime.Today,
            RecipientInstitutionId = incoming.SenderInstitutionId,
            RecipientInstitutionSnapshot = incoming.SenderInstitutionSnapshot,
            Subject = $"Cevap: {incoming.Subject}",
            Content = body,
            RelatedIncomingId = incoming.Id,
            RelatedIncomingLabel = incoming.LinkDisplay,
            Status = "Taslak"
        };
        LoadOutgoingForm(_currentOutgoing);
        CorrespondenceTabs.SelectedIndex = 1;
        OutgoingStatusMessage.Text = $"{incoming.RegistrationNumber} gelen evrakına bağlı cevap taslağı oluşturuldu. Metni kontrol edip kaydedin.";
    }

    private void NewOutgoing_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_currentOutgoing.RegistrationNumber))
            foreach (var oldAttachment in _currentOutgoing.Attachments) CorrespondenceStore.DeleteAttachmentFile(oldAttachment);
        _currentOutgoing = new OutgoingCorrespondence();
        _loadingOutgoing = true;
        OutgoingGrid.SelectedItem = null;
        OutgoingNumberBox.Text = "Kaydetme sırasında otomatik oluşturulur";
        OutgoingDatePicker.SelectedDate = DateTime.Today;
        OutgoingInstitutionCombo.SelectedItem = null;
        OutgoingSubjectBox.Text = string.Empty;
        OutgoingPersonnelCombo.SelectedItem = null;
        OutgoingRelationCombo.SelectedItem = null;
        OutgoingContentBox.Text = string.Empty;
        OutgoingStatusCombo.SelectedItem = "Taslak";
        OutgoingShipmentMethodCombo.SelectedItem = null;
        OutgoingSentDatePicker.SelectedDate = null;
        OutgoingShipmentReferenceBox.Text = string.Empty;
        OutgoingNotesBox.Text = string.Empty;
        OutgoingAttachmentsList.ItemsSource = _currentOutgoing.Attachments;
        OutgoingStatusMessage.Text = "Yeni giden evrak kaydı hazır. Kayıt numarası kaydederken üretilecek.";
        _loadingOutgoing = false;
    }

    private void LoadOutgoingForm(OutgoingCorrespondence item)
    {
        _currentOutgoing = item;
        _loadingOutgoing = true;
        OutgoingNumberBox.Text = item.RegistrationNumber;
        OutgoingDatePicker.SelectedDate = item.DocumentDate;
        OutgoingInstitutionCombo.SelectedValue = item.RecipientInstitutionId;
        OutgoingSubjectBox.Text = item.Subject;
        OutgoingPersonnelCombo.SelectedValue = item.PreparedByPersonnelId;
        OutgoingRelationCombo.SelectedValue = item.RelatedIncomingId;
        OutgoingContentBox.Text = item.Content;
        OutgoingStatusCombo.SelectedItem = item.Status;
        OutgoingShipmentMethodCombo.SelectedItem = item.ShipmentMethod;
        OutgoingSentDatePicker.SelectedDate = item.SentDate;
        OutgoingShipmentReferenceBox.Text = item.ShipmentReference;
        OutgoingNotesBox.Text = item.Notes;
        OutgoingAttachmentsList.ItemsSource = item.Attachments;
        OutgoingStatusMessage.Text = $"{item.RegistrationNumber} kaydı düzenleniyor.";
        _loadingOutgoing = false;
    }

    private void SaveOutgoing_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var institution = OutgoingInstitutionCombo.SelectedItem as ReferenceEntity;
            var personnel = OutgoingPersonnelCombo.SelectedItem as ReferenceEntity;
            var related = OutgoingRelationCombo.SelectedItem as IncomingCorrespondence;
            _currentOutgoing.DocumentDate = OutgoingDatePicker.SelectedDate ?? DateTime.Today;
            _currentOutgoing.RecipientInstitutionId = institution?.Id;
            _currentOutgoing.RecipientInstitutionSnapshot = institution?.Name ?? string.Empty;
            _currentOutgoing.Subject = OutgoingSubjectBox.Text.Trim();
            _currentOutgoing.PreparedByPersonnelId = personnel?.Id;
            _currentOutgoing.PreparedBySnapshot = FormatPersonnel(personnel);
            _currentOutgoing.RelatedIncomingId = related?.Id;
            _currentOutgoing.RelatedIncomingLabel = related?.LinkDisplay ?? string.Empty;
            _currentOutgoing.Content = OutgoingContentBox.Text;
            _currentOutgoing.Status = OutgoingStatusCombo.SelectedItem?.ToString() ?? "Taslak";
            _currentOutgoing.ShipmentMethod = OutgoingShipmentMethodCombo.SelectedItem?.ToString() ?? string.Empty;
            _currentOutgoing.SentDate = OutgoingSentDatePicker.SelectedDate;
            _currentOutgoing.ShipmentReference = OutgoingShipmentReferenceBox.Text.Trim();
            _currentOutgoing.Notes = OutgoingNotesBox.Text.Trim();
            _store.SaveOutgoing(_currentOutgoing);
            RefreshOutgoing(_currentOutgoing.Id);
            OutgoingStatusMessage.Text = $"Giden evrak kaydedildi: {_currentOutgoing.RegistrationNumber}";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Giden evrak kaydedilemedi.\n{ex.Message}", "Kayıt hatası", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void MarkOutgoingSent_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_currentOutgoing.RegistrationNumber))
        {
            MessageBox.Show("Gönderildi işaretlemek için önce giden evrakı kaydedin.", "Gönderim", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        OutgoingStatusCombo.SelectedItem = "Gönderildi";
        if (OutgoingSentDatePicker.SelectedDate is null) OutgoingSentDatePicker.SelectedDate = DateTime.Today;
        SaveOutgoing_Click(sender, e);
    }

    private static string FormatPersonnel(ReferenceEntity? person)
    {
        if (person is null) return string.Empty;
        return string.IsNullOrWhiteSpace(person.Category) ? person.Name : $"{person.Name} – {person.Category}";
    }

    private void AddIncomingAttachment_Click(object sender, RoutedEventArgs e)
        => AddAttachment("IN", _currentIncoming.Id, _currentIncoming.Attachments, IncomingAttachmentsList, SaveIncoming_Click);

    private void AddOutgoingAttachment_Click(object sender, RoutedEventArgs e)
        => AddAttachment("OUT", _currentOutgoing.Id, _currentOutgoing.Attachments, OutgoingAttachmentsList, SaveOutgoing_Click);

    private void AddAttachment(string ownerType, Guid ownerId, List<CorrespondenceAttachment> list, ListBox target,
        RoutedEventHandler saveHandler)
    {
        var dialog = new OpenFileDialog { Title = "Evraka eklenecek dosyaları seçin", Multiselect = true, Filter = "Desteklenen belgeler|*.pdf;*.doc;*.docx;*.xls;*.xlsx;*.jpg;*.jpeg;*.png|Tüm dosyalar|*.*" };
        if (dialog.ShowDialog() != true) return;
        foreach (var source in dialog.FileNames)
        {
            try
            {
                var storedPath = _store.CopyAttachment(source, ownerType, ownerId);
                var info = new FileInfo(storedPath);
                list.Add(new CorrespondenceAttachment { FileName = Path.GetFileName(source), StoredPath = storedPath, SizeBytes = info.Length });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"'{Path.GetFileName(source)}' eklenemedi.\n{ex.Message}", "Dosya eki", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        target.ItemsSource = null;
        target.ItemsSource = list;
        var isExistingRecord = ownerType == "IN"
            ? !string.IsNullOrWhiteSpace(_currentIncoming.RegistrationNumber)
            : !string.IsNullOrWhiteSpace(_currentOutgoing.RegistrationNumber);
        if (isExistingRecord) saveHandler(this, new RoutedEventArgs());
    }

    private static void OpenSelectedAttachment(ListBox list)
    {
        if (list.SelectedItem is not CorrespondenceAttachment attachment)
        {
            MessageBox.Show("Açmak için ek listesinden bir dosya seçin.", "Dosya eki", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!File.Exists(attachment.StoredPath))
        {
            MessageBox.Show("Dosya bulunamadı. Tam yedek geri yüklemesini kontrol edin.", "Dosya eki", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        try { Process.Start(new ProcessStartInfo(attachment.StoredPath) { UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show($"Dosya açılamadı.\n{ex.Message}", "Dosya eki", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OpenIncomingAttachment_Click(object sender, RoutedEventArgs e) => OpenSelectedAttachment(IncomingAttachmentsList);
    private void OpenOutgoingAttachment_Click(object sender, RoutedEventArgs e) => OpenSelectedAttachment(OutgoingAttachmentsList);

    private void RemoveIncomingAttachment_Click(object sender, RoutedEventArgs e)
        => RemoveAttachment(IncomingAttachmentsList, _currentIncoming.Attachments, "IN", _currentIncoming.Id, SaveIncoming_Click);

    private void RemoveOutgoingAttachment_Click(object sender, RoutedEventArgs e)
        => RemoveAttachment(OutgoingAttachmentsList, _currentOutgoing.Attachments, "OUT", _currentOutgoing.Id, SaveOutgoing_Click);

    private void RemoveAttachment(ListBox listBox, List<CorrespondenceAttachment> items, string ownerType, Guid ownerId, RoutedEventHandler saveHandler)
    {
        if (listBox.SelectedItem is not CorrespondenceAttachment attachment)
        {
            MessageBox.Show("Kaldırmak için bir ek seçin.", "Dosya eki", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (MessageBox.Show($"'{attachment.FileName}' eki kaldırılsın mı?", "Ek kaldırma", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        items.Remove(attachment);
        CorrespondenceStore.DeleteAttachmentFile(attachment);
        listBox.ItemsSource = null;
        listBox.ItemsSource = items;
        var isExistingRecord = ownerType == "IN"
            ? !string.IsNullOrWhiteSpace(_currentIncoming.RegistrationNumber)
            : !string.IsNullOrWhiteSpace(_currentOutgoing.RegistrationNumber);
        if (isExistingRecord) saveHandler(this, new RoutedEventArgs());
    }
}

using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Microsoft.Win32;
using System.Text.Json;
using EskipazarWpfStarter.Models;
using EskipazarWpfStarter.Services;

namespace EskipazarWpfStarter;

public partial class MainWindow : Window
{
    private readonly DocumentStore _store = new();
    private readonly ObservableCollection<OfficialDocument> _documents = new();
    private OfficialDocument? _selected;
    private bool _loadingForm;

    private static readonly string[] Statuses =
    {
        "Taslak", "Paraf Bekliyor", "Kontrolde", "Makam Onayında", "İmzalandı", "Gönderildi"
    };

    public MainWindow()
    {
        InitializeComponent();
        DocumentsGrid.ItemsSource = _documents;
        foreach (var item in _store.Load().OrderByDescending(x => x.Date))
            _documents.Add(item);
        StatusFilter.SelectedIndex = 0;
        RefreshList();
        ClearForm();
    }

    private void RefreshCount(int visibleCount)
    {
        CountText.Text = $"{visibleCount} / {_documents.Count} kayıt gösteriliyor";
    }

    private void RefreshList()
    {
        var query = SearchBox.Text.Trim();
        var selectedFilter = (StatusFilter.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Tüm durumlar";
        IEnumerable<OfficialDocument> filtered = _documents;

        if (!string.IsNullOrWhiteSpace(query))
        {
            filtered = filtered.Where(x =>
                x.Number.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                x.Subject.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                x.Recipient.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                x.PreparedBy.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                x.Content.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                x.Notes.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                x.Date.ToString("dd.MM.yyyy").Contains(query, StringComparison.CurrentCultureIgnoreCase));
        }

        if (selectedFilter != "Tüm durumlar")
            filtered = filtered.Where(x => x.Status == selectedFilter);

        var fromDate = FromDatePicker?.SelectedDate?.Date;
        var toDate = ToDatePicker?.SelectedDate?.Date;
        if (fromDate.HasValue)
            filtered = filtered.Where(x => x.Date.Date >= fromDate.Value);
        if (toDate.HasValue)
            filtered = filtered.Where(x => x.Date.Date <= toDate.Value);

        var list = filtered.OrderByDescending(x => x.Date).ThenBy(x => x.Number).ToList();
        DocumentsGrid.ItemsSource = list;
        RefreshCount(list.Count);
        UpdateDashboard();
    }

    private void UpdateDashboard()
    {
        TotalKpiText.Text = _documents.Count.ToString();
        ActiveKpiText.Text = _documents.Count(x => x.Status != "Gönderildi").ToString();
        ApprovalKpiText.Text = _documents.Count(x => x.Status is "Paraf Bekliyor" or "Makam Onayında").ToString();
        SentKpiText.Text = _documents.Count(x => x.Status == "Gönderildi").ToString();
    }

    private void DateFilter_Changed(object sender, RoutedEventArgs e)
    {
        if (FromDatePicker?.SelectedDate is DateTime from &&
            ToDatePicker?.SelectedDate is DateTime to && from.Date > to.Date)
        {
            StatusMessage.Text = "Başlangıç tarihi bitiş tarihinden sonra olamaz.";
            return;
        }
        if (SearchBox is not null)
            RefreshList();
    }

    private void ThisMonth_Click(object sender, RoutedEventArgs e)
    {
        var today = DateTime.Today;
        FromDatePicker.SelectedDate = new DateTime(today.Year, today.Month, 1);
        ToDatePicker.SelectedDate = new DateTime(today.Year, today.Month,
            DateTime.DaysInMonth(today.Year, today.Month));
        RefreshList();
    }

    private void ClearDateFilter_Click(object sender, RoutedEventArgs e)
    {
        FromDatePicker.SelectedDate = null;
        ToDatePicker.SelectedDate = null;
        RefreshList();
    }

    private void ClearForm()
    {
        _loadingForm = true;
        _selected = null;
        DatePicker.SelectedDate = DateTime.Today;
        NumberBox.Text = GenerateNextNumber(DatePicker.SelectedDate.Value);
        SubjectBox.Text = "";
        RecipientBox.Text = "";
        StatusBox.SelectedIndex = 0;
        PreparedByBox.Text = "";
        ContentBox.Text = "";
        NotesBox.Text = "";
        AttachmentsList.ItemsSource = null;
        ActivityList.ItemsSource = null;
        DocumentsGrid.SelectedItem = null;
        StatusMessage.Text = "Yeni kayıt hazır.";
        _loadingForm = false;
    }

    private void LoadForm(OfficialDocument doc)
    {
        _loadingForm = true;
        _selected = doc;
        NumberBox.Text = doc.Number;
        DatePicker.SelectedDate = doc.Date;
        SubjectBox.Text = doc.Subject;
        RecipientBox.Text = doc.Recipient;
        StatusBox.SelectedIndex = Math.Max(0, Array.IndexOf(Statuses, doc.Status));
        PreparedByBox.Text = doc.PreparedBy;
        ContentBox.Text = doc.Content;
        NotesBox.Text = doc.Notes;
        AttachmentsList.ItemsSource = doc.Attachments;
        ActivityList.ItemsSource = _store.GetActivities(doc.Id)
            .Select(a => new { Details = $"{a.Timestamp:dd.MM.yyyy HH:mm} • {a.Action} — {a.Details} ({a.Actor})" }).ToList();
        StatusMessage.Text = "Kayıt düzenleniyor.";
        _loadingForm = false;
    }

    private void DocumentsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loadingForm && DocumentsGrid.SelectedItem is OfficialDocument doc)
            LoadForm(doc);
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshList();

    private void New_Click(object sender, RoutedEventArgs e) => ClearForm();

    private void DocumentsNav_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Text = "";
        StatusFilter.SelectedIndex = 0;
        FromDatePicker.SelectedDate = null;
        ToDatePicker.SelectedDate = null;
        ClearForm();
        RefreshList();
    }

    private void CorrespondenceNav_Click(object sender, RoutedEventArgs e)
    {
        var window = new CorrespondenceWindow { Owner = this };
        window.ShowDialog();
    }

    private void WorkflowNav_Click(object sender, RoutedEventArgs e)
    {
        var window = new WorkflowWindow { Owner = this };
        window.ShowDialog();
    }

    private void InstitutionsNav_Click(object sender, RoutedEventArgs e)
    {
        var window = new ReferenceDataWindow(ReferenceEntityType.Institution) { Owner = this };
        window.ShowDialog();
    }

    private void PersonnelNav_Click(object sender, RoutedEventArgs e)
    {
        var window = new ReferenceDataWindow(ReferenceEntityType.Personnel) { Owner = this };
        window.ShowDialog();
    }

    private void TemplatesNav_Click(object sender, RoutedEventArgs e)
    {
        var window = new ReferenceDataWindow(ReferenceEntityType.LetterTemplate) { Owner = this };
        window.ShowDialog();
    }

    private void SelectInstitution_Click(object sender, RoutedEventArgs e)
    {
        var window = new ReferenceDataWindow(ReferenceEntityType.Institution, selectionMode: true) { Owner = this };
        if (window.ShowDialog() == true && window.SelectedRecord is { } institution)
            RecipientBox.Text = institution.Name;
    }

    private void SelectPersonnel_Click(object sender, RoutedEventArgs e)
    {
        var window = new ReferenceDataWindow(ReferenceEntityType.Personnel, selectionMode: true) { Owner = this };
        if (window.ShowDialog() == true && window.SelectedRecord is { } personnel)
            PreparedByBox.Text = string.IsNullOrWhiteSpace(personnel.Category)
                ? personnel.Name
                : $"{personnel.Name} – {personnel.Category}";
    }

    private void ApplyTemplate_Click(object sender, RoutedEventArgs e)
    {
        var window = new ReferenceDataWindow(ReferenceEntityType.LetterTemplate, selectionMode: true) { Owner = this };
        if (window.ShowDialog() != true || window.SelectedRecord is not { } template) return;

        if (string.IsNullOrWhiteSpace(SubjectBox.Text) && !string.IsNullOrWhiteSpace(template.Info2))
            SubjectBox.Text = template.Info2;

        var text = template.Info3 ?? string.Empty;
        text = text.Replace("{{Subject}}", SubjectBox.Text.Trim(), StringComparison.OrdinalIgnoreCase)
                   .Replace("{{Recipient}}", RecipientBox.Text.Trim(), StringComparison.OrdinalIgnoreCase)
                   .Replace("{{DocumentNumber}}", NumberBox.Text.Trim(), StringComparison.OrdinalIgnoreCase)
                   .Replace("{{DocumentDate}}", (DatePicker.SelectedDate ?? DateTime.Today).ToString("dd.MM.yyyy"), StringComparison.OrdinalIgnoreCase)
                   .Replace("{{PreparedBy}}", PreparedByBox.Text.Trim(), StringComparison.OrdinalIgnoreCase);
        ContentBox.Text = text;
        if (!string.IsNullOrWhiteSpace(template.Info4)) NotesBox.Text = template.Info4;
        StatusMessage.Text = $"'{template.Name}' şablonu aktarıldı. Göndermeden önce tüm alanları kontrol edin.";
    }

    private OfficialDocument ReadFormIntoDocument(OfficialDocument doc)
    {
        var selectedDate = DatePicker.SelectedDate ?? DateTime.Today;
        doc.Number = string.IsNullOrWhiteSpace(NumberBox.Text)
            ? GenerateNextNumber(selectedDate)
            : NumberBox.Text.Trim();
        doc.Date = selectedDate;
        doc.Subject = SubjectBox.Text.Trim();
        doc.Recipient = RecipientBox.Text.Trim();
        doc.Status = (StatusBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Taslak";
        doc.PreparedBy = PreparedByBox.Text.Trim();
        doc.Content = ContentBox.Text;
        doc.Notes = NotesBox.Text;
        AttachmentsList.ItemsSource = doc.Attachments;
        return doc;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SubjectBox.Text))
        {
            MessageBox.Show("Konu alanı boş bırakılamaz.", "Kontrol", MessageBoxButton.OK, MessageBoxImage.Warning);
            SubjectBox.Focus();
            return;
        }

        var candidateNumber = string.IsNullOrWhiteSpace(NumberBox.Text)
            ? GenerateNextNumber(DatePicker.SelectedDate ?? DateTime.Today)
            : NumberBox.Text.Trim();
        var duplicate = _documents.FirstOrDefault(x =>
            x.Id != (_selected?.Id ?? Guid.Empty) &&
            string.Equals(x.Number.Trim(), candidateNumber, StringComparison.CurrentCultureIgnoreCase));
        if (duplicate is not null)
        {
            MessageBox.Show($"'{candidateNumber}' evrak numarası başka bir kayıtta kullanılıyor. Lütfen farklı bir numara girin.",
                "Evrak numarası kontrolü", MessageBoxButton.OK, MessageBoxImage.Warning);
            NumberBox.Focus();
            NumberBox.SelectAll();
            return;
        }

        var isNew = _selected is null;
        var doc = ReadFormIntoDocument(_selected ?? new OfficialDocument());

        if (isNew)
            _documents.Add(doc);

        _store.Save(_documents);
        _store.AddActivity(doc.Id, isNew ? "Evrak oluşturuldu" : "Evrak güncellendi", doc.Subject,
            string.IsNullOrWhiteSpace(doc.PreparedBy) ? Environment.UserName : doc.PreparedBy);
        _selected = doc;
        AttachmentsList.ItemsSource = doc.Attachments;
        ActivityList.ItemsSource = _store.GetActivities(doc.Id)
            .Select(a => new { Details = $"{a.Timestamp:dd.MM.yyyy HH:mm} • {a.Action} — {a.Details} ({a.Actor})" }).ToList();
        NumberBox.Text = doc.Number;
        RefreshList();
        StatusMessage.Text = "Kayıt yerel olarak kaydedildi.";
    }

    private string GenerateNextNumber(DateTime date)
    {
        var prefix = date.Year.ToString() + "/";
        var max = 0;
        foreach (var existing in _documents.Where(x => x.Number.StartsWith(prefix, StringComparison.Ordinal)))
        {
            var tail = existing.Number.Substring(prefix.Length);
            if (int.TryParse(tail, out var value) && value > max)
                max = value;
        }
        return $"{prefix}{max + 1:000}";
    }

    private void StatusFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (StatusFilter is not null && SearchBox is not null)
            RefreshList();
    }

    private void AdvanceWorkflow_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            MessageBox.Show("Aşamayı ilerletmek için önce kayıt seçin ve kaydedin.",
                "İş akışı", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (string.IsNullOrWhiteSpace(SubjectBox.Text))
        {
            MessageBox.Show("Konu alanı boş bırakılamaz.");
            return;
        }

        ReadFormIntoDocument(_selected);
        var index = Array.IndexOf(Statuses, _selected.Status);
        if (index < 0) index = 0;
        if (index >= Statuses.Length - 1)
        {
            StatusMessage.Text = "Bu kayıt son aşamada: Gönderildi.";
            return;
        }

        var previousStatus = _selected.Status;
        _selected.Status = Statuses[index + 1];
        StatusBox.SelectedIndex = index + 1;
        NumberBox.Text = _selected.Number;
        _store.Save(_documents);
        _store.AddActivity(_selected.Id, "İşlem aşaması değişti", $"{previousStatus} → {_selected.Status}",
            string.IsNullOrWhiteSpace(_selected.PreparedBy) ? Environment.UserName : _selected.PreparedBy);
        ActivityList.ItemsSource = _store.GetActivities(_selected.Id)
            .Select(a => new { Details = $"{a.Timestamp:dd.MM.yyyy HH:mm} • {a.Action} — {a.Details} ({a.Actor})" }).ToList();
        RefreshList();
        StatusMessage.Text = $"İşlem aşaması '{_selected.Status}' olarak güncellendi. Bu alan yalnızca takip amaçlıdır; elektronik imza veya resmî onay yerine geçmez.";
    }

    private void ExportWord_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            MessageBox.Show("Word çıktısı için önce bir evrak seçin.");
            return;
        }

        ReadFormIntoDocument(_selected);
        var dialog = new SaveFileDialog
        {
            Title = "Word uyumlu RTF dosyası kaydet",
            Filter = "RTF belgesi (*.rtf)|*.rtf",
            FileName = $"{SafeFileName(_selected.Number)}_{SafeFileName(_selected.Subject)}.rtf"
        };
        if (dialog.ShowDialog() != true) return;

        var rtf = BuildRtf(_selected);
        File.WriteAllText(dialog.FileName, rtf, System.Text.Encoding.ASCII);
        StatusMessage.Text = "RTF çıktısı oluşturuldu. Microsoft Word ile açabilirsiniz.";
    }

    private static string SafeFileName(string value)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            value = value.Replace(c, '_');
        return string.IsNullOrWhiteSpace(value) ? "Evrak" : value.Trim();
    }

    private static string RtfEscape(string text)
    {
        var result = new System.Text.StringBuilder();
        foreach (char c in text)
        {
            if (c == '\\') result.Append(@"\\");
            else if (c == '{') result.Append(@"\{");
            else if (c == '}') result.Append(@"\}");
            else if (c == '\n') result.Append(@"\line ");
            else if (c <= 127) result.Append(c);
            else result.Append(@"\u").Append((short)c).Append('?');
        }
        return result.ToString();
    }

    private static string BuildRtf(OfficialDocument doc)
    {
        var body = new System.Text.StringBuilder();
        body.Append(@"{\rtf1\ansi\deff0{\fonttbl{\f0 Times New Roman;}}\f0\fs24 \qc\b ");
        body.Append(RtfEscape("T.C."));
        body.Append(@"\line ").Append(RtfEscape("ESKİPAZAR KAYMAKAMLIĞI"));
        body.Append(@"\line ").Append(RtfEscape("Sosyal Yardımlaşma ve Dayanışma Vakfı"));
        body.Append(@"\b0\par\par ");
        body.Append(@"\ql\b Sayı: \b0 ").Append(RtfEscape(doc.Number)).Append(@"\line ");
        body.Append(@"\b Konu: \b0 ").Append(RtfEscape(doc.Subject)).Append(@"\line ");
        body.Append(@"\b Tarih: \b0 ").Append(doc.Date.ToString("dd.MM.yyyy")).Append(@"\par\par ");
        body.Append(RtfEscape(doc.Recipient)).Append(@"\par\par ");
        body.Append(RtfEscape(doc.Content)).Append(@"\par\par\qr\b ");
        body.Append(RtfEscape(doc.PreparedBy)).Append(@"\b0\par}");
        return body.ToString();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            StatusMessage.Text = "Silmek için önce listeden bir kayıt seçin.";
            return;
        }
        var result = MessageBox.Show($"'{_selected.Subject}' kaydı silinsin mi?",
            "Silme onayı", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (result != MessageBoxResult.Yes) return;

        var deletedId = _selected.Id;
        _documents.Remove(_selected);
        _store.Save(_documents);
        try { _store.DeleteAttachmentFolder(deletedId); } catch { }
        RefreshList();
        ClearForm();
        StatusMessage.Text = "Kayıt silindi.";
    }

    private static string Csv(string? value)
    {
        value ??= string.Empty;
        return "\"" + value.Replace("\"", "\"\"").Replace("\r\n", "\n").Replace("\r", "\n") + "\"";
    }

    private void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Evrak listesini CSV olarak dışa aktar",
            Filter = "CSV dosyası (*.csv)|*.csv",
            FileName = $"Eskipazar_Evrak_Listesi_{DateTime.Now:yyyyMMdd_HHmm}.csv"
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            var rows = new List<string> { "Evrak No;Tarih;Konu;Muhatap;Durum;Hazırlayan;Notlar;Ek Sayısı" };
            foreach (var d in _documents.OrderByDescending(x => x.Date))
                rows.Add(string.Join(";", Csv(d.Number), Csv(d.Date.ToString("dd.MM.yyyy")), Csv(d.Subject),
                    Csv(d.Recipient), Csv(d.Status), Csv(d.PreparedBy), Csv(d.Notes), Csv(d.Attachments.Count.ToString())));
            File.WriteAllText(dialog.FileName, string.Join("\r\n", rows), new System.Text.UTF8Encoding(true));
            StatusMessage.Text = "Evrak listesi CSV olarak dışa aktarıldı. Dosyada kurum içi bilgiler bulunabilir; güvenli saklayın.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"CSV dışa aktarılamadı: {ex.Message}", "Dışa aktarma", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ExportActivitiesCsv_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "İşlem geçmişini CSV olarak dışa aktar",
            Filter = "CSV dosyası (*.csv)|*.csv",
            FileName = $"Eskipazar_Islem_Gecmisi_{DateTime.Now:yyyyMMdd_HHmm}.csv"
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            var all = _store.GetAllActivities();
            var rows = new List<string> { "Zaman;Evrak ID;Evrak No;Konu;İşlem;Detay;İşlemi Yapan" };
            foreach (var a in all)
            {
                var doc = _documents.FirstOrDefault(x => x.Id == a.DocumentId);
                rows.Add(string.Join(";", Csv(a.Timestamp.ToString("dd.MM.yyyy HH:mm:ss")), Csv(a.DocumentId.ToString()),
                    Csv(doc?.Number ?? "(kayıt silinmiş)"), Csv(doc?.Subject ?? ""), Csv(a.Action), Csv(a.Details), Csv(a.Actor)));
            }
            File.WriteAllText(dialog.FileName, string.Join("\r\n", rows), new System.Text.UTF8Encoding(true));
            StatusMessage.Text = $"İşlem geçmişi ({all.Count} kayıt) CSV olarak dışa aktarıldı.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"İşlem geçmişi dışa aktarılamadı: {ex.Message}", "Dışa aktarma", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "JSON yedek dosyası kaydet",
            Filter = "JSON dosyası (*.json)|*.json",
            FileName = $"Eskipazar_Evrak_Yedek_{DateTime.Now:yyyyMMdd_HHmm}.json"
        };
        if (dialog.ShowDialog() != true) return;
        File.WriteAllText(dialog.FileName, JsonSerializer.Serialize(_documents, new JsonSerializerOptions { WriteIndented = true }));
        StatusMessage.Text = "JSON yedeği oluşturuldu. Dosya eklerinin kendileri bu JSON'a dahil değildir; Attachments klasörünü de ayrıca yedekleyin.";
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "JSON yedek dosyası seç", Filter = "JSON dosyası (*.json)|*.json" };
        if (dialog.ShowDialog() != true) return;
        try
        {
            var imported = JsonSerializer.Deserialize<List<OfficialDocument>>(File.ReadAllText(dialog.FileName));
            if (imported is null) throw new InvalidDataException("Yedek dosyası okunamadı.");
            var confirm = MessageBox.Show("Mevcut kayıtlar yedekteki kayıtlarla değiştirilsin mi?",
                "Yedek yükleme", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;
            _documents.Clear();
            foreach (var item in imported) _documents.Add(item);
            _store.Save(_documents);
            RefreshList();
            ClearForm();
            StatusMessage.Text = "Yedek geri yüklendi. Ek dosyalar ayrı klasör yedeğinden geri alınmalıdır.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Yedek yüklenemedi: {ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void FullBackup_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Tam uygulama yedeği oluştur",
            Filter = "ZIP yedek (*.zip)|*.zip",
            FileName = $"EskipazarSYDV_TamYedek_{DateTime.Now:yyyyMMdd_HHmm}.zip"
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            _store.CreateFullBackup(dialog.FileName);
            StatusMessage.Text = "Tam yedek oluşturuldu: veritabanı ve ek dosyalar ZIP içinde.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Tam yedek oluşturulamadı: {ex.Message}", "Yedekleme", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void FullRestore_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Tam ZIP yedeğini seç", Filter = "ZIP yedek (*.zip)|*.zip" };
        if (dialog.ShowDialog() != true) return;
        var confirm = MessageBox.Show(
            "Seçilen tam yedek mevcut veritabanı ve ek dosyalarının yerini alacak. Mevcut veritabanı ayrıca güvenlik kopyası olarak saklanır. Devam edilsin mi?",
            "Tam yedekten geri yükleme", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;
        try
        {
            _store.RestoreFullBackup(dialog.FileName);
            _documents.Clear();
            foreach (var item in _store.Load().OrderByDescending(x => x.Date)) _documents.Add(item);
            RefreshList();
            ClearForm();
            StatusMessage.Text = "Tam yedek geri yüklendi. Önceki veritabanı güvenlik kopyası olarak uygulama klasöründe tutuluyor.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Yedek geri yüklenemedi: {ex.Message}", "Geri yükleme", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void AddAttachment_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Evraka eklenecek dosyayı seç", Multiselect = true, Filter = "Tüm dosyalar (*.*)|*.*" };
        if (dialog.ShowDialog() != true) return;
        var doc = _selected ?? ReadFormIntoDocument(new OfficialDocument());
        foreach (var source in dialog.FileNames)
        {
            try
            {
                var stored = _store.CopyAttachment(source, doc.Id);
                var info = new FileInfo(stored);
                doc.Attachments.Add(new DocumentAttachment { FileName = Path.GetFileName(source), StoredPath = stored, SizeBytes = info.Length });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Dosya eklenemedi: {Path.GetFileName(source)}\n{ex.Message}", "Dosya eki", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        if (_selected is null)
        {
            _selected = doc;
            _documents.Add(doc);
        }
        AttachmentsList.ItemsSource = null;
        AttachmentsList.ItemsSource = doc.Attachments;
        _store.Save(_documents);
        _store.AddActivity(doc.Id, "Dosya eki eklendi", string.Join(", ", dialog.FileNames.Select(x => Path.GetFileName(x))),
            string.IsNullOrWhiteSpace(doc.PreparedBy) ? Environment.UserName : doc.PreparedBy);
        ActivityList.ItemsSource = _store.GetActivities(doc.Id)
            .Select(a => new { Details = $"{a.Timestamp:dd.MM.yyyy HH:mm} • {a.Action} — {a.Details} ({a.Actor})" }).ToList();
        RefreshList();
        StatusMessage.Text = "Dosya eki kaydedildi. Evrak kaydını ayrıca kontrol edip Kaydet düğmesine basın.";
    }

    private void OpenAttachment_Click(object sender, RoutedEventArgs e)
    {
        if (AttachmentsList.SelectedItem is not DocumentAttachment attachment)
        {
            MessageBox.Show("Açmak için listeden bir ek seçin."); return;
        }
        if (!File.Exists(attachment.StoredPath))
        {
            MessageBox.Show("Ek dosya bulunamadı. Yedekten geri yüklenmiş olabilir."); return;
        }
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(attachment.StoredPath) { UseShellExecute = true });
        }
        catch (Exception ex) { MessageBox.Show($"Dosya açılamadı: {ex.Message}"); }
    }

    private void RemoveAttachment_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null || AttachmentsList.SelectedItem is not DocumentAttachment attachment)
        {
            MessageBox.Show("Kaldırmak için kayıtlı bir evrak eki seçin."); return;
        }
        if (MessageBox.Show($"'{attachment.FileName}' eki kayıttan kaldırılsın mı?", "Ek kaldırma", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        _selected.Attachments.Remove(attachment);
        try { if (File.Exists(attachment.StoredPath)) File.Delete(attachment.StoredPath); } catch { }
        AttachmentsList.ItemsSource = null; AttachmentsList.ItemsSource = _selected.Attachments;
        _store.Save(_documents);
        _store.AddActivity(_selected.Id, "Dosya eki kaldırıldı", attachment.FileName,
            string.IsNullOrWhiteSpace(_selected.PreparedBy) ? Environment.UserName : _selected.PreparedBy);
        ActivityList.ItemsSource = _store.GetActivities(_selected.Id)
            .Select(a => new { Details = $"{a.Timestamp:dd.MM.yyyy HH:mm} • {a.Action} — {a.Details} ({a.Actor})" }).ToList();
        StatusMessage.Text = "Ek kaldırıldı.";
    }

    private void Print_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            MessageBox.Show("Yazdırmak için önce kayıt seçin.");
            return;
        }

        var doc = new FlowDocument { PageWidth = 793.7, PageHeight = 1122.5, PagePadding = new Thickness(75, 65, 75, 65) };
        doc.Blocks.Add(new Paragraph(new Run("T.C.\nESKİPAZAR KAYMAKAMLIĞI\nSosyal Yardımlaşma ve Dayanışma Vakfı"))
        {
            TextAlignment = TextAlignment.Center,
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 35)
        });
        doc.Blocks.Add(new Paragraph(new Run($"Sayı : {_selected.Number}\nKonu : {_selected.Subject}\nTarih : {_selected.Date:dd.MM.yyyy}"))
        {
            FontSize = 12,
            Margin = new Thickness(0, 0, 0, 25)
        });
        doc.Blocks.Add(new Paragraph(new Run(_selected.Recipient)) { FontWeight = FontWeights.Bold, FontSize = 12 });
        doc.Blocks.Add(new Paragraph(new Run(_selected.Content)) { FontSize = 12, TextAlignment = TextAlignment.Justify, Margin = new Thickness(0, 25, 0, 35) });
        doc.Blocks.Add(new Paragraph(new Run(_selected.PreparedBy)) { TextAlignment = TextAlignment.Right, FontSize = 12, FontWeight = FontWeights.Bold });

        var printDialog = new PrintDialog();
        if (printDialog.ShowDialog() == true)
        {
            IDocumentPaginatorSource paginator = doc;
            printDialog.PrintDocument(paginator.DocumentPaginator, "Eskipazar SYDV Resmî Yazı");
        }
    }
}

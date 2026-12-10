using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using EskipazarWpfStarter.Models;

namespace EskipazarWpfStarter;

public partial class ReferenceRecordEditorWindow : Window
{
    private readonly ReferenceEntityType _entityType;
    private readonly ReferenceEntity _source;
    private readonly Dictionary<string, TextBox> _textBoxes = new();
    private CheckBox? _option1;
    private CheckBox? _option2;
    private CheckBox? _isActive;

    private sealed record FieldDefinition(string Key, string Label, bool Multiline = false, int Height = 34);

    public ReferenceEntity? Result { get; private set; }

    public ReferenceRecordEditorWindow(ReferenceEntityType entityType, ReferenceEntity? existing = null)
    {
        InitializeComponent();
        _entityType = entityType;
        _source = existing is null ? new ReferenceEntity { EntityType = entityType } : Copy(existing);
        BuildEditor();
    }

    private static ReferenceEntity Copy(ReferenceEntity item) => new()
    {
        Id = item.Id, EntityType = item.EntityType, Name = item.Name, Category = item.Category,
        Info1 = item.Info1, Info2 = item.Info2, Info3 = item.Info3, Info4 = item.Info4, Info5 = item.Info5,
        Option1 = item.Option1, Option2 = item.Option2, IsActive = item.IsActive,
        CreatedAt = item.CreatedAt, UpdatedAt = item.UpdatedAt
    };

    private void BuildEditor()
    {
        var (title, subtitle, definitions, option1Label, option2Label) = _entityType switch
        {
            ReferenceEntityType.Institution => (
                "Kurum Kaydı", "Muhatap kurumun tanım ve iletişim bilgilerini girin.",
                new[]
                {
                    new FieldDefinition(nameof(ReferenceEntity.Name), "Kurum adı *"),
                    new FieldDefinition(nameof(ReferenceEntity.Category), "Kurum türü"),
                    new FieldDefinition(nameof(ReferenceEntity.Info1), "İl / İlçe"),
                    new FieldDefinition(nameof(ReferenceEntity.Info2), "Telefon"),
                    new FieldDefinition(nameof(ReferenceEntity.Info3), "E-posta"),
                    new FieldDefinition(nameof(ReferenceEntity.Info4), "Adres", true, 70),
                    new FieldDefinition(nameof(ReferenceEntity.Info5), "Yetkili kişi / unvan")
                }, null, null),
            ReferenceEntityType.Personnel => (
                "Personel Kaydı", "Personel ve görev bilgilerini girin. Yetkiler bu sürümde yalnızca tanım alanıdır; gerçek kullanıcı güvenliği sağlamaz.",
                new[]
                {
                    new FieldDefinition(nameof(ReferenceEntity.Name), "Ad soyad *"),
                    new FieldDefinition(nameof(ReferenceEntity.Category), "Unvan"),
                    new FieldDefinition(nameof(ReferenceEntity.Info1), "Birim / görev yeri"),
                    new FieldDefinition(nameof(ReferenceEntity.Info2), "Telefon"),
                    new FieldDefinition(nameof(ReferenceEntity.Info3), "E-posta"),
                    new FieldDefinition(nameof(ReferenceEntity.Info4), "İmza makamı / imza unvanı"),
                    new FieldDefinition(nameof(ReferenceEntity.Info5), "Görev açıklaması", true, 58)
                }, "Paraf yetkisi tanımı", "Onay yetkisi tanımı"),
            _ => (
                "Yazışma Şablonu", "Şablon metninde {{Subject}}, {{Recipient}}, {{BodyText}}, {{DocumentNumber}}, {{DocumentDate}} gibi alanlar kullanabilirsiniz.",
                new[]
                {
                    new FieldDefinition(nameof(ReferenceEntity.Name), "Şablon adı *"),
                    new FieldDefinition(nameof(ReferenceEntity.Category), "Kategori"),
                    new FieldDefinition(nameof(ReferenceEntity.Info1), "Açıklama"),
                    new FieldDefinition(nameof(ReferenceEntity.Info2), "Varsayılan konu"),
                    new FieldDefinition(nameof(ReferenceEntity.Info3), "Yazı metni", true, 190),
                    new FieldDefinition(nameof(ReferenceEntity.Info4), "Ek / dağıtım notu", true, 70)
                }, null, null)
        };

        EditorTitle.Text = title;
        EditorSubtitle.Text = subtitle;
        foreach (var field in definitions) AddTextField(field);

        if (option1Label is not null) _option1 = AddCheckBox(option1Label, _source.Option1);
        if (option2Label is not null) _option2 = AddCheckBox(option2Label, _source.Option2);
        _isActive = AddCheckBox("Kayıt aktif", _source.IsActive);
    }

    private void AddTextField(FieldDefinition definition)
    {
        var label = new TextBlock
        {
            Text = definition.Label,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            Margin = new Thickness(0, 7, 0, 2)
        };
        var value = typeof(ReferenceEntity).GetProperty(definition.Key)?.GetValue(_source)?.ToString() ?? string.Empty;
        var box = new TextBox
        {
            Text = value,
            MinHeight = definition.Height,
            AcceptsReturn = definition.Multiline,
            TextWrapping = TextWrapping.Wrap,
            VerticalContentAlignment = definition.Multiline ? VerticalAlignment.Top : VerticalAlignment.Center,
            VerticalScrollBarVisibility = definition.Multiline ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
            Padding = new Thickness(9, 7, 9, 7),
            Margin = new Thickness(0, 1, 0, 4)
        };
        if (definition.Multiline) box.Height = definition.Height;
        EditorFieldsPanel.Children.Add(label);
        EditorFieldsPanel.Children.Add(box);
        _textBoxes[definition.Key] = box;
    }

    private CheckBox AddCheckBox(string label, bool value)
    {
        var checkBox = new CheckBox
        {
            Content = label,
            IsChecked = value,
            Margin = new Thickness(0, 8, 0, 2),
            FontSize = 13
        };
        EditorFieldsPanel.Children.Add(checkBox);
        return checkBox;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = _textBoxes[nameof(ReferenceEntity.Name)].Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show("Ad alanı zorunludur.", "Eksik bilgi", MessageBoxButton.OK, MessageBoxImage.Warning);
            _textBoxes[nameof(ReferenceEntity.Name)].Focus();
            return;
        }

        _source.Name = name;
        foreach (var (key, box) in _textBoxes)
            typeof(ReferenceEntity).GetProperty(key)?.SetValue(_source, box.Text.Trim());
        _source.Option1 = _option1?.IsChecked == true;
        _source.Option2 = _option2?.IsChecked == true;
        _source.IsActive = _isActive?.IsChecked == true;
        Result = _source;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}

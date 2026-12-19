using Microsoft.Data.Sqlite;
using System.ComponentModel;

namespace GurvanHelniiToli;

public partial class MainForm : Form
{
    private readonly DictionaryStore store = new();
    private DictionaryData data = new();
    private bool refreshing = true;
    private Guid? selectedId;

    public MainForm()
    {
        InitializeComponent();
        if (LicenseManager.UsageMode == LicenseUsageMode.Designtime) return;
        try { data = store.Load(); }
        catch (Exception ex) { MessageBox.Show("SQLite өгөгдлийн сан нээхэд алдаа гарлаа.\n" + ex.Message); throw; }
        var favoriteMenu = new ContextMenuStrip(components!);
        favoriteMenu.Items.Add("Санасан жагсаалтаас хасах", null, (_, _) => RemoveFavorite());
        gridFavorites.ContextMenuStrip = favoriteMenu;
        gridFavorites.CellMouseDown += FavoriteMouseDown;
        gridFavorites.CellDoubleClick += FavoriteDoubleClick;
        var aboutMenu = new ContextMenuStrip(components!);
        aboutMenu.Items.Add("Оюутны мэдээлэл засах", null, (_, _) => EditStudent());
        btnAbout.ContextMenuStrip = aboutMenu;
        refreshing = false;
        RefreshGrids();
    }

    private bool Save(Action write)
    {
        try
        {
            write();
            data = store.Load();
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Өгөгдөл шинэчлэхэд алдаа гарлаа.\n" + ex.Message,
                "Алдаа", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private bool Matches(Word word)
    {
        string query = txtSearch.Text.Trim();
        if (query.Length == 0) return true;
        bool Contains(string value) => value.Contains(query, StringComparison.OrdinalIgnoreCase);
        return cmbLanguage.SelectedIndex switch
        {
            1 => Contains(word.English),
            2 => Contains(word.Mongolian),
            3 => Contains(word.Russian),
            _ => Contains(word.English) || Contains(word.Mongolian) || Contains(word.Russian)
        };
    }

    private void RefreshGrids(Guid? selectId = null)
    {
        refreshing = true;
        try
        {
            gridWords.Rows.Clear();
            int number = 1;
            int selectedIndex = -1;
            foreach (Word word in data.Words.Where(Matches))
            {
                int index = gridWords.Rows.Add(number++, word.English, word.Mongolian, word.Russian);
                gridWords.Rows[index].Tag = word.Id;
                if (word.Id == selectId) selectedIndex = index;
            }
            gridWords.ClearSelection();
            gridWords.CurrentCell = null;
            if (selectedIndex >= 0)
            {
                gridWords.CurrentCell = gridWords.Rows[selectedIndex].Cells[0];
                gridWords.Rows[selectedIndex].Selected = true;
            }
            gridFavorites.Rows.Clear();
            foreach (Guid id in data.Favorites.Distinct())
            {
                Word? word = data.Words.Find(w => w.Id == id);
                if (word == null) continue;
                int index = gridFavorites.Rows.Add($"{word.English} - {word.Mongolian} - {word.Russian}");
                gridFavorites.Rows[index].Tag = word.Id;
            }
            gridFavorites.ClearSelection();
            gridFavorites.CurrentCell = null;
            lblStatus.Text = $"Нийт: {data.Words.Count} үг · Санасан: {gridFavorites.Rows.Count}";
        }
        finally { refreshing = false; }
        WordSelectionChanged(this, EventArgs.Empty);
    }

    private void SearchChanged(object? sender, EventArgs e)
    {
        if (!refreshing) RefreshGrids(selectedId);
    }

    private void WordSelectionChanged(object? sender, EventArgs e)
    {
        if (refreshing) return;
        if (gridWords.CurrentRow?.Tag is Guid id && gridWords.CurrentRow.Selected)
        {
            Word? word = data.Words.Find(w => w.Id == id);
            if (word == null) return;
            selectedId = id;
            txtEnglish.Text = word.English;
            txtMongolian.Text = word.Mongolian;
            txtRussian.Text = word.Russian;
            btnRemember.Text = data.Favorites.Contains(id) ? "Санаснаас хасах" : "Санах";
        }
        else
        {
            selectedId = null;
            txtEnglish.Clear();
            txtMongolian.Clear();
            txtRussian.Clear();
            btnRemember.Text = "Санах";
        }
        btnEdit.Enabled = btnDelete.Enabled = btnRemember.Enabled = selectedId.HasValue;
    }

    private bool ReadFields(out string en, out string mn, out string ru)
    {
        en = txtEnglish.Text.Trim();
        mn = txtMongolian.Text.Trim();
        ru = txtRussian.Text.Trim();
        if (en.Length > 0 && mn.Length > 0 && ru.Length > 0) return true;
        MessageBox.Show(this, "Англи, Монгол, Орос гурван талбарыг бөглөнө үү.",
            "Анхааруулга", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    private bool IsDuplicate(string en, string mn, string ru, Guid? except = null)
    {
        bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        return data.Words.Any(w => w.Id != except && Same(w.English, en) && Same(w.Mongolian, mn) && Same(w.Russian, ru));
    }

    private void AddClick(object? sender, EventArgs e)
    {
        if (!ReadFields(out string en, out string mn, out string ru)) return;
        if (IsDuplicate(en, mn, ru)) { ShowDuplicate(); return; }
        Word word = new(en, mn, ru);
        if (Save(() => store.Add(word))) ShowWord(word.Id);
    }

    private void EditClick(object? sender, EventArgs e)
    {
        Word? word = data.Words.Find(w => w.Id == selectedId);
        if (word == null || !ReadFields(out string en, out string mn, out string ru)) return;
        if (IsDuplicate(en, mn, ru, word.Id)) { ShowDuplicate(); return; }
        var updated = new Word(en, mn, ru) { Id = word.Id };
        if (Save(() => store.Update(updated))) ShowWord(word.Id);
    }

    private void ShowDuplicate() => MessageBox.Show(this, "Энэ үг аль хэдийн бүртгэгдсэн байна.",
        "Анхааруулга", MessageBoxButtons.OK, MessageBoxIcon.Information);

    private void ShowWord(Guid id)
    {
        refreshing = true;
        txtSearch.Clear();
        cmbLanguage.SelectedIndex = 0;
        refreshing = false;
        RefreshGrids(id);
        if (gridWords.CurrentRow is DataGridViewRow row)
            gridWords.FirstDisplayedScrollingRowIndex = row.Index;
    }

    private void DeleteClick(object? sender, EventArgs e)
    {
        Word? word = data.Words.Find(w => w.Id == selectedId);
        if (word == null) return;
        if (MessageBox.Show(this, $"'{word.English}' үгийг устгах уу?", "Устгах",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        if (Save(() => store.Delete(word.Id))) RefreshGrids();
    }

    private void ClearClick(object? sender, EventArgs e)
    {
        refreshing = true;
        gridWords.ClearSelection();
        gridWords.CurrentCell = null;
        refreshing = false;
        WordSelectionChanged(this, EventArgs.Empty);
        txtEnglish.Focus();
    }

    private void RememberClick(object? sender, EventArgs e)
    {
        if (selectedId is not Guid id) return;
        if (Save(() => store.SetFavorite(id, !data.Favorites.Contains(id)))) RefreshGrids(id);
    }

    private void FavoriteMouseDown(object? sender, DataGridViewCellMouseEventArgs e)
    {
        if (e.RowIndex < 0 || e.Button != MouseButtons.Right) return;
        gridFavorites.CurrentCell = gridFavorites.Rows[e.RowIndex].Cells[0];
        gridFavorites.Rows[e.RowIndex].Selected = true;
    }

    private void FavoriteDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex >= 0 && gridFavorites.Rows[e.RowIndex].Tag is Guid id) ShowWord(id);
    }

    private void RemoveFavorite()
    {
        if (gridFavorites.CurrentRow?.Tag is not Guid id) return;
        if (Save(() => store.SetFavorite(id, false))) RefreshGrids(selectedId);
    }

    private void AboutClick(object? sender, EventArgs e)
    {
        MessageBox.Show(this, $"ГУРВАН ХЭЛНИЙ ТОЛЬ БИЧИГ\n\nХөгжүүлсэн: {data.StudentName}\nКод: {data.StudentCode}\nСургууль: МУБИС\nХувилбар: 2.0\nОн: 2026\n\nАнгли, Монгол, Орос хэлний үг хайх, нэмэх, засах, устгах, санах программ.\n\nАшигласан технологи: C#, SQLite", "Программын тайлбар", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void EditStudent()
    {
        using var form = new Form
        {
            Text = "Оюутны мэдээлэл", ClientSize = new Size(350, 145),
            StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false
        };
        var nameBox = new TextBox { Location = new Point(110, 15), Width = 225, Text = data.StudentName };
        var codeBox = new TextBox { Location = new Point(110, 50), Width = 225, Text = data.StudentCode };
        var ok = new Button { Text = "Хадгалах", Location = new Point(155, 100), Width = 85, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Болих", Location = new Point(250, 100), Width = 85, DialogResult = DialogResult.Cancel };
        form.Controls.AddRange(new Control[] {
            new Label { Text = "Оюутны нэр:", Location = new Point(12, 18), AutoSize = true }, nameBox,
            new Label { Text = "Оюутны код:", Location = new Point(12, 53), AutoSize = true }, codeBox, ok, cancel
        });
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        if (form.ShowDialog(this) != DialogResult.OK) return;
        Save(() => store.SaveStudent(nameBox.Text.Trim(), codeBox.Text.Trim()));
    }
}

public sealed class Word
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string English { get; set; } = "";
    public string Mongolian { get; set; } = "";
    public string Russian { get; set; } = "";
    public Word() { }
    public Word(string english, string mongolian, string russian)
    {
        English = english;
        Mongolian = mongolian;
        Russian = russian;
    }
}

public sealed class DictionaryData
{
    public List<Word> Words { get; set; } = new();
    public List<Guid> Favorites { get; set; } = new();
    public string StudentName { get; set; } = "Нэрээ оруулна уу";
    public string StudentCode { get; set; } = "Кодоо оруулна уу";
}

internal sealed class DictionaryStore
{
    private readonly string dataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GurvanHelniiToli");

    private SqliteConnection OpenDatabase()
    {
        Directory.CreateDirectory(dataFolder);
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path.Combine(dataFolder, "toli.db"), Pooling = false }.ToString());
        db.Open();
        try
        {
            using var cmd = db.CreateCommand();
            cmd.CommandText = "ATTACH DATABASE $path AS saved;";
            cmd.Parameters.AddWithValue("$path", Path.Combine(dataFolder, "saved.db"));
            cmd.ExecuteNonQuery();
            cmd.Parameters.Clear();
            cmd.CommandText = @"CREATE TABLE IF NOT EXISTS words(id TEXT PRIMARY KEY, english TEXT NOT NULL, mongolian TEXT NOT NULL, russian TEXT NOT NULL);
                CREATE TABLE IF NOT EXISTS saved.saved_words(word_id TEXT PRIMARY KEY);
                CREATE TABLE IF NOT EXISTS settings(key TEXT PRIMARY KEY, value TEXT NOT NULL);";
            cmd.ExecuteNonQuery();
            return db;
        }
        catch { db.Dispose(); throw; }
    }

    public DictionaryData Load()
    {
        using var db = OpenDatabase();
        UpgradeVocabulary(db);
        var data = new DictionaryData();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id, english, mongolian, russian FROM words ORDER BY rowid";
        using (var reader = cmd.ExecuteReader())
            while (reader.Read()) data.Words.Add(new Word(reader.GetString(1), reader.GetString(2), reader.GetString(3)) { Id = Guid.Parse(reader.GetString(0)) });
        cmd.CommandText = "SELECT word_id FROM saved.saved_words ORDER BY rowid";
        using (var reader = cmd.ExecuteReader())
            while (reader.Read()) data.Favorites.Add(Guid.Parse(reader.GetString(0)));
        cmd.CommandText = "SELECT key, value FROM settings";
        using (var reader = cmd.ExecuteReader())
            while (reader.Read())
            {
                switch (reader.GetString(0))
                {
                    case "name": data.StudentName = reader.GetString(1); break;
                    case "code": data.StudentCode = reader.GetString(1); break;
                }
            }
        return data;
    }

    private static void UpgradeVocabulary(SqliteConnection db)
    {
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT 1 FROM settings WHERE key='everyday_v1'";
        if (cmd.ExecuteScalar() != null) { tx.Commit(); return; }

        cmd.CommandText = "CREATE TABLE IF NOT EXISTS archived_numbers AS SELECT * FROM words WHERE 0";
        cmd.ExecuteNonQuery();
        foreach (var number in Vocabulary.LegacyNumbers)
        {
            BindWord(cmd, number);
            cmd.CommandText = @"INSERT INTO archived_numbers SELECT * FROM words
                WHERE english=$en AND mongolian=$mn AND russian=$ru
                AND id NOT IN (SELECT word_id FROM saved.saved_words)";
            cmd.ExecuteNonQuery();
        }
        cmd.Parameters.Clear();
        cmd.CommandText = "DELETE FROM words WHERE id IN (SELECT id FROM archived_numbers)";
        cmd.ExecuteNonQuery();
        foreach (var word in Vocabulary.Everyday)
        {
            BindWord(cmd, word);
            cmd.Parameters.AddWithValue("$id", word.Id.ToString());
            cmd.CommandText = @"INSERT INTO words(id,english,mongolian,russian)
                SELECT $id,$en,$mn,$ru WHERE NOT EXISTS
                (SELECT 1 FROM words WHERE english=$en COLLATE NOCASE AND mongolian=$mn AND russian=$ru)";
            cmd.ExecuteNonQuery();
        }
        cmd.Parameters.Clear();
        cmd.CommandText = "INSERT OR REPLACE INTO settings VALUES('initialized','1'),('everyday_v1','1')";
        cmd.ExecuteNonQuery();
        tx.Commit();
    }

    private static void BindWord(SqliteCommand cmd, Word word)
    {
        cmd.Parameters.Clear();
        cmd.Parameters.AddWithValue("$en", word.English);
        cmd.Parameters.AddWithValue("$mn", word.Mongolian);
        cmd.Parameters.AddWithValue("$ru", word.Russian);
    }

    private void Execute(string sql, Guid? id = null, Word? word = null,
                         string? name = null, string? code = null)
    {
        using var db = OpenDatabase();
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        if (word != null) BindWord(cmd, word);
        if (id.HasValue) cmd.Parameters.AddWithValue("$id", id.Value.ToString());
        if (name != null) cmd.Parameters.AddWithValue("$name", name);
        if (code != null) cmd.Parameters.AddWithValue("$code", code);
        cmd.ExecuteNonQuery();
        tx.Commit();
    }

    public void Add(Word word) =>
        Execute("INSERT INTO words(id,english,mongolian,russian) VALUES($id,$en,$mn,$ru)", word.Id, word);

    public void Update(Word word) =>
        Execute("UPDATE words SET english=$en,mongolian=$mn,russian=$ru WHERE id=$id", word.Id, word);

    public void Delete(Guid id) =>
        Execute("DELETE FROM saved.saved_words WHERE word_id=$id; DELETE FROM words WHERE id=$id", id);

    public void SetFavorite(Guid id, bool remember) =>
        Execute(remember ? "INSERT OR IGNORE INTO saved.saved_words VALUES($id)"
                         : "DELETE FROM saved.saved_words WHERE word_id=$id", id);

    public void SaveStudent(string name, string code) =>
        Execute("INSERT OR REPLACE INTO settings VALUES('name',$name),('code',$code)", name: name, code: code);
}

internal static class Vocabulary
{
    // Англи, Монгол, Орос
    internal static readonly Word[] Everyday =
    {
        new("book", "ном", "книга"),
        new("notebook", "дэвтэр", "тетрадь"),
        new("pencil", "харандаа", "карандаш"),
        new("pen", "үзэг", "ручка"),
        new("school", "сургууль", "школа"),
        new("teacher", "багш", "учитель"),
        new("student", "оюутан", "студент"),
        new("lesson", "хичээл", "урок"),
        new("library", "номын сан", "библиотека"),
        new("dictionary", "толь бичиг", "словарь"),
        new("house", "байшин", "дом"),
        new("door", "хаалга", "дверь"),
        new("window", "цонх", "окно"),
        new("table", "ширээ", "стол"),
        new("chair", "сандал", "стул"),
        new("clock", "цаг", "часы"),
        new("bed", "ор", "кровать"),
        new("mirror", "толь", "зеркало"),
        new("key", "түлхүүр", "ключ"),
        new("lamp", "чийдэн", "лампа"),
        new("water", "ус", "вода"),
        new("bread", "талх", "хлеб"),
        new("milk", "сүү", "молоко"),
        new("tea", "цай", "чай"),
        new("apple", "алим", "яблоко"),
        new("egg", "өндөг", "яйцо"),
        new("soup", "шөл", "суп"),
        new("salt", "давс", "соль"),
        new("sugar", "элсэн чихэр", "сахар"),
        new("meat", "мах", "мясо"),
        new("sun", "нар", "солнце"),
        new("moon", "сар", "луна"),
        new("star", "од", "звезда"),
        new("sky", "тэнгэр", "небо"),
        new("cloud", "үүл", "облако"),
        new("rain", "бороо", "дождь"),
        new("snow", "цас", "снег"),
        new("mountain", "уул", "гора"),
        new("river", "гол", "река"),
        new("tree", "мод", "дерево"),
        new("car", "автомашин", "автомобиль"),
        new("bus", "автобус", "автобус"),
        new("train", "галт тэрэг", "поезд"),
        new("airplane", "нисэх онгоц", "самолёт"),
        new("bicycle", "унадаг дугуй", "велосипед"),
        new("road", "зам", "дорога"),
        new("bridge", "гүүр", "мост"),
        new("city", "хот", "город"),
        new("street", "гудамж", "улица"),
        new("shop", "дэлгүүр", "магазин"),
        new("computer", "компьютер", "компьютер"),
        new("keyboard", "гарын товчлуур", "клавиатура"),
        new("screen", "дэлгэц", "экран"),
        new("phone", "утас", "телефон"),
        new("printer", "хэвлэгч", "принтер"),
        new("file", "файл", "файл"),
        new("folder", "хавтас", "папка"),
        new("password", "нууц үг", "пароль"),
        new("network", "сүлжээ", "сеть"),
        new("database", "өгөгдлийн сан", "база данных"),
    };

    // Өмнөх хувилбарын жишээ үгсийг гурван хэлээр нь танина.
    internal static readonly Word[] LegacyNumbers =
    {
        new("one", "нэг", "один"),
        new("two", "хоёр", "два"),
        new("three", "гурав", "три"),
        new("four", "дөрөв", "четыре"),
        new("five", "тав", "пять"),
        new("six", "зургаа", "шесть"),
        new("seven", "долоо", "семь"),
        new("eight", "найм", "восемь"),
        new("nine", "ес", "девять"),
        new("ten", "арав", "десять"),
        new("eleven", "арван нэг", "одиннадцать"),
        new("twelve", "арван хоёр", "двенадцать"),
        new("thirteen", "арван гурав", "тринадцать"),
        new("fourteen", "арван дөрөв", "четырнадцать"),
        new("fifteen", "арван тав", "пятнадцать"),
        new("sixteen", "арван зургаа", "шестнадцать"),
        new("seventeen", "арван долоо", "семнадцать"),
        new("eighteen", "арван найм", "восемнадцать"),
        new("nineteen", "арван ес", "девятнадцать"),
        new("twenty", "хорь", "двадцать"),
    };
}

using System.ComponentModel;
using Microsoft.Data.Sqlite;

namespace GurvanHelniiToli;

public partial class MainForm : Form
{
    private readonly string dataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GurvanHelniiToli");
    private DictionaryData data = new();
    private bool refreshing = true;
    private Guid? selectedId;

    public MainForm()
    {
        InitializeComponent();
        if (LicenseManager.UsageMode == LicenseUsageMode.Designtime) return;
        try { LoadData(); }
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

    private void LoadData()
    {
        using var db = OpenDatabase();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id, english, mongolian, russian FROM words ORDER BY rowid";
        using (var reader = cmd.ExecuteReader())
            while (reader.Read()) data.Words.Add(new Word(reader.GetString(1), reader.GetString(2), reader.GetString(3)) { Id = Guid.Parse(reader.GetString(0)) });
        cmd.CommandText = "SELECT word_id FROM saved.saved_words ORDER BY rowid";
        using (var reader = cmd.ExecuteReader())
            while (reader.Read()) data.Favorites.Add(Guid.Parse(reader.GetString(0)));
        cmd.CommandText = "SELECT key, value FROM settings";
        bool initialized = false;
        using (var reader = cmd.ExecuteReader())
            while (reader.Read())
            {
                switch (reader.GetString(0))
                {
                    case "name": data.StudentName = reader.GetString(1); break;
                    case "code": data.StudentCode = reader.GetString(1); break;
                    case "initialized": initialized = true; break;
                }
            }
        if (!initialized)
        {
            if (data.Words.Count == 0)
            {
                string[] en = { "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen", "twenty" };
                string[] mn = { "нэг", "хоёр", "гурав", "дөрөв", "тав", "зургаа", "долоо", "найм", "ес", "арав", "арван нэг", "арван хоёр", "арван гурав", "арван дөрөв", "арван тав", "арван зургаа", "арван долоо", "арван найм", "арван ес", "хорь" };
                string[] ru = { "один", "два", "три", "четыре", "пять", "шесть", "семь", "восемь", "девять", "десять", "одиннадцать", "двенадцать", "тринадцать", "четырнадцать", "пятнадцать", "шестнадцать", "семнадцать", "восемнадцать", "девятнадцать", "двадцать" };
                for (int i = 0; i < en.Length; i++) data.Words.Add(new Word(en[i], mn[i], ru[i]));
            }
            SaveData();
        }
    }

    private void SaveData()
    {
        try
        {
            using var db = OpenDatabase();
            using var tx = db.BeginTransaction();
            void Run(string sql, params (string Key, string Value)[] args)
            {
                using var cmd = db.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = sql;
                foreach (var arg in args) cmd.Parameters.AddWithValue(arg.Key, arg.Value);
                cmd.ExecuteNonQuery();
            }
            Run("DELETE FROM words; DELETE FROM saved.saved_words;");
            foreach (var word in data.Words)
                Run("INSERT INTO words VALUES($id,$en,$mn,$ru)", ("$id",word.Id.ToString()), ("$en",word.English), ("$mn",word.Mongolian), ("$ru",word.Russian));
            foreach (var id in data.Favorites.Distinct())
                Run("INSERT INTO saved.saved_words VALUES($id)", ("$id",id.ToString()));
            Run("INSERT OR REPLACE INTO settings VALUES('name',$n),('code',$c),('initialized','1')", ("$n",data.StudentName), ("$c",data.StudentCode));
            tx.Commit();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Өгөгдөл хадгалахад алдаа гарлаа.\n" + ex.Message, "Алдаа", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
        data.Words.Add(word);
        SaveData();
        ShowWord(word.Id);
    }

    private void EditClick(object? sender, EventArgs e)
    {
        Word? word = data.Words.Find(w => w.Id == selectedId);
        if (word == null || !ReadFields(out string en, out string mn, out string ru)) return;
        if (IsDuplicate(en, mn, ru, word.Id)) { ShowDuplicate(); return; }
        word.English = en;
        word.Mongolian = mn;
        word.Russian = ru;
        SaveData();
        ShowWord(word.Id);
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
        data.Words.Remove(word);
        data.Favorites.RemoveAll(id => id == word.Id);
        SaveData();
        RefreshGrids();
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
        if (data.Favorites.Contains(id)) data.Favorites.RemoveAll(x => x == id);
        else data.Favorites.Add(id);
        SaveData();
        RefreshGrids(id);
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
        data.Favorites.RemoveAll(x => x == id);
        SaveData();
        RefreshGrids(selectedId);
    }

    private void AboutClick(object? sender, EventArgs e)
    {
        MessageBox.Show(this, $"ГУРВАН ХЭЛНИЙ ТОЛЬ БИЧИГ\n\nХөгжүүлсэн: {data.StudentName}\nКод: {data.StudentCode}\nСургууль: МУБИС\nХувилбар: 1.0\nОн: 2026\n\nАнгли, Монгол, Орос хэлний үг хайх, нэмэх, засах, устгах, санах программ.\n\nАшигласан технологи: C#, SQLite", "Программын тайлбар", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
        data.StudentName = nameBox.Text.Trim();
        data.StudentCode = codeBox.Text.Trim();
        SaveData();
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

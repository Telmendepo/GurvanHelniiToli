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

using System.Reflection;
using System.Windows.Forms;
using XhanniHaze.Model;
using XhanniHaze.Services;
using XhanniHaze.UI;

namespace XhanniHaze.Tests;

public sealed class AccessibilityAndTrayTests
{
    private static readonly BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    private static List<MenuItemModel> CreateItems() => new()
    {
        new MenuItemModel { Type = ItemType.Exe, Name = "Bloc de notas", Path = @"C:\Desktop\Bloc de notas.lnk" },
        new MenuItemModel { Type = ItemType.Folder, Name = "Música", Path = @"C:\Desktop\Música" },
        new MenuItemModel { Type = ItemType.Exe, Name = "Proyectos", Path = @"C:\Desktop\Proyectos" }
    };

    private static void ConfigurePanelState(MenuPanel panel, IReadOnlyList<MenuItemModel> items, bool searchOpen, string query = "")
    {
        var allItems = (List<MenuItemModel>)typeof(MenuPanel).GetField("_allItems", NonPublicInstance)!.GetValue(panel)!;
        allItems.Clear();
        allItems.AddRange(items);

        typeof(MenuPanel).GetField("_searchOpen", NonPublicInstance)!.SetValue(panel, searchOpen);
        typeof(MenuPanel).GetField("_searchQuery", NonPublicInstance)!.SetValue(panel, query);

        typeof(MenuPanel).GetMethod("ApplyFilter", NonPublicInstance)!.Invoke(panel, null);
        typeof(MenuPanel).GetMethod("ResizeForContent", NonPublicInstance)!.Invoke(panel, null);
    }

    [Fact]
    public void MenuPanel_GetAccessibleElements_DefaultMode_HasDescriptiveNamesForAllControls()
    {
        using var panel = new MenuPanel();
        List<MenuItemModel> items = CreateItems();
        ConfigurePanelState(panel, items, searchOpen: false);

        IReadOnlyList<AccessibleElement> elements = panel.GetAccessibleElements();

        Assert.Equal(3 + items.Count, elements.Count);
        Assert.All(elements, e =>
        {
            Assert.False(string.IsNullOrWhiteSpace(e.Name));
            Assert.False(string.IsNullOrWhiteSpace(e.Role));
            Assert.True(e.Bounds.Width > 0 && e.Bounds.Height > 0);
        });

        Assert.Contains(elements, e => e.Name == "Buscar (Ctrl+F)" && e.Role == "button");
        Assert.Contains(elements, e =>
            (e.Name == "Ocultar iconos del escritorio" || e.Name == "Mostrar iconos del escritorio") &&
            e.Role == "button");
        Assert.Contains(elements, e => e.Name == "Cerrar" && e.Role == "button");

        foreach (MenuItemModel item in items)
        {
            Assert.Contains(elements, e => e.Name == item.Name && e.Role == "listitem");
        }
    }

    [Fact]
    public void MenuPanel_GetAccessibleElements_SearchMode_IncludesSearchTextboxAndFilteredItems()
    {
        using var panel = new MenuPanel();
        List<MenuItemModel> items = CreateItems();
        ConfigurePanelState(panel, items, searchOpen: true, query: "musica");

        IReadOnlyList<AccessibleElement> elements = panel.GetAccessibleElements();

        Assert.Equal(3 + 1, elements.Count);
        Assert.All(elements, e =>
        {
            Assert.False(string.IsNullOrWhiteSpace(e.Name));
            Assert.False(string.IsNullOrWhiteSpace(e.Role));
            Assert.True(e.Bounds.Width > 0 && e.Bounds.Height > 0);
        });

        Assert.Contains(elements, e => e.Name == "Buscar en el escritorio" && e.Role == "textbox");
        Assert.Contains(elements, e =>
            (e.Name == "Ocultar iconos del escritorio" || e.Name == "Mostrar iconos del escritorio") &&
            e.Role == "button");
        Assert.Contains(elements, e => e.Name == "Cerrar" && e.Role == "button");
        Assert.Contains(elements, e => e.Name == "Música" && e.Role == "listitem");
    }

    [Fact]
    public void TrayIcon_MenuItems_MatchExactSpanishCopyAndAccessibleNamesWithoutHkcu()
    {
        using var tray = new TrayIcon();
        ContextMenuStrip menu = tray.Menu;

        Assert.False(string.IsNullOrWhiteSpace(menu.AccessibleName));

        ToolStripMenuItem[] topItems = menu.Items.OfType<ToolStripMenuItem>().ToArray();
        Assert.Equal(
            new[]
            {
                "Abrir panel",
                "Ocultar iconos del escritorio",
                "Recargar configuración",
                "Editar configuración",
                "Iniciar con Windows",
                "Salir de Xhanni Haze"
            },
            topItems.Select(i => i.Text).ToArray());

        ToolStripMenuItem startupMenu = topItems.Single(i => i.Text == "Iniciar con Windows");
        ToolStripMenuItem[] startupSubItems = startupMenu.DropDownItems.OfType<ToolStripMenuItem>().ToArray();
        Assert.Equal(
            new[]
            {
                "Al iniciar sesión",
                "Con el Programador de tareas",
                "No"
            },
            startupSubItems.Select(i => i.Text).ToArray());

        foreach (ToolStripMenuItem item in topItems.Concat(startupSubItems))
        {
            Assert.False(string.IsNullOrWhiteSpace(item.AccessibleName));
            Assert.DoesNotContain("HKCU", item.Text ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("HKCU", item.AccessibleName ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        // Alternar etiqueta de visibilidad del escritorio
        tray.SetDesktopVisible(false);
        ToolStripMenuItem desktopItem = topItems[1];
        Assert.Equal("Mostrar iconos del escritorio", desktopItem.Text);
        Assert.Equal("Mostrar iconos del escritorio", desktopItem.AccessibleName);

        tray.SetDesktopVisible(true);
        Assert.Equal("Ocultar iconos del escritorio", desktopItem.Text);
        Assert.Equal("Ocultar iconos del escritorio", desktopItem.AccessibleName);
    }

    [Fact]
    public void ShellIcons_DoesNotDefineAddOverlaysFlag()
    {
        FieldInfo[] fields = typeof(ShellIcons).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

        Assert.DoesNotContain(fields, f =>
            f.Name.Contains("ADDOVERLAYS", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(fields, f =>
            f.FieldType == typeof(uint) && (uint)f.GetRawConstantValue()! == 0x000000020u);
    }
}

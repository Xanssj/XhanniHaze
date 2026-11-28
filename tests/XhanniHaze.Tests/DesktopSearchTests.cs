using XhanniHaze.Model;
using XhanniHaze.Services;

namespace XhanniHaze.Tests;

public sealed class DesktopSearchTests
{
    private static List<MenuItemModel> CreateSampleItems() => new()
    {
        new MenuItemModel { Type = ItemType.Exe, Name = "Bloc de notas", Path = @"C:\Desktop\Bloc de notas.lnk" },
        new MenuItemModel { Type = ItemType.Folder, Name = "Música", Path = @"C:\Desktop\Música" },
        new MenuItemModel { Type = ItemType.Folder, Name = "Imagenes", Path = @"C:\Desktop\Imagenes" },
        new MenuItemModel { Type = ItemType.Exe, Name = "Canción favorita", Path = @"C:\Desktop\Canción favorita.mp3" },
        new MenuItemModel { Type = ItemType.Folder, Name = "Proyectos 2026", Path = @"C:\Desktop\Proyectos 2026" }
    };

    [Fact]
    public void Filter_IsCaseInsensitive()
    {
        List<MenuItemModel> items = CreateSampleItems();

        List<MenuItemModel> result = DesktopSearch.Filter(items, "NOTAS");

        MenuItemModel match = Assert.Single(result);
        Assert.Equal("Bloc de notas", match.Name);
    }

    [Theory]
    [InlineData("musica", "Música")]
    [InlineData("imágenes", "Imagenes")]
    [InlineData("cancion", "Canción favorita")]
    [InlineData("CANCION", "Canción favorita")]
    public void Filter_IsDiacriticAndAccentInsensitive(string query, string expectedName)
    {
        List<MenuItemModel> items = CreateSampleItems();

        List<MenuItemModel> result = DesktopSearch.Filter(items, query);

        MenuItemModel match = Assert.Single(result);
        Assert.Equal(expectedName, match.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t  \r\n")]
    public void Filter_WithNullEmptyOrWhitespaceQuery_ReturnsAllItems(string? query)
    {
        List<MenuItemModel> items = CreateSampleItems();

        List<MenuItemModel> result = DesktopSearch.Filter(items, query);

        Assert.Equal(items.Count, result.Count);
        Assert.Equal(items.Select(i => i.Name), result.Select(i => i.Name));
        Assert.NotSame(items, result);
    }

    [Fact]
    public void Filter_WithNoMatches_ReturnsEmptyList()
    {
        List<MenuItemModel> items = CreateSampleItems();

        List<MenuItemModel> result = DesktopSearch.Filter(items, "inexistente-xyz-123");

        Assert.Empty(result);
    }

    [Fact]
    public void Filter_DoesNotMutateInputList()
    {
        List<MenuItemModel> items = CreateSampleItems();
        string[] originalOrder = items.Select(i => i.Name).ToArray();

        List<MenuItemModel> filtered = DesktopSearch.Filter(items, "musica");
        filtered.Clear();

        Assert.Equal(originalOrder.Length, items.Count);
        Assert.Equal(originalOrder, items.Select(i => i.Name).ToArray());
    }
}

using System.Text.Json;
using Core.Domain;
using Core.Storage;

namespace Core.Tests;

public sealed class FileCatalogStoreTests
{
    [Fact]
    public void Export_PreservesLegacyCatalogWithZeroQuantityAndNote()
    {
        string path = Path.Combine(Path.GetTempPath(), $"crossapp-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, """
                [{"Id":"P-1","Sku":"SKU-1","Name":"Гвинт","Unit":"шт","Quantity":0,"Note":"Полиця А"}]
                """);
            Assert.Equal(1, new FileCatalogStore(path).ExportTo());

            string json = File.ReadAllText(path);
            Assert.Contains("Гвинт", json);
            using var document = JsonDocument.Parse(json);
            var entry = document.RootElement[0];
            Assert.Equal("P-1", entry.GetProperty("id").GetString());
            Assert.Equal(0, entry.GetProperty("quantity").GetInt32());
            Assert.Equal("Полиця А", entry.GetProperty("note").GetString());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Import_WithInvalidSecondRecord_PreservesExistingCatalog()
    {
        string path = Path.Combine(Path.GetTempPath(), $"crossapp-{Guid.NewGuid():N}.json");
        string input = Path.ChangeExtension(path, ".import.json");
        var store = new FileCatalogStore(path);
        try
        {
            store.Add(Product.Create("old", "SKU-1", "Гвинт", "шт", 10));
            string before = File.ReadAllText(path);
            File.WriteAllText(input, """
                [
                  {"id":"new","sku":"SKU-2","name":"Кабель","unit":"м","quantity":2},
                  {"id":"invalid","sku":"SKU-3","name":"Цемент","unit":"мішок","quantity":-1}
                ]
                """);

            Assert.Throws<DomainException>(() => store.ImportFrom(input, "шт"));
            Assert.Equal(before, File.ReadAllText(path));
            Assert.Equal("old", Assert.Single(store.List()).Id);
        }
        finally
        {
            File.Delete(input);
            File.Delete(path);
        }
    }
}

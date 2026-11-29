using System.Dynamic;

using FluentAssertions;

using IHFiction.FictionApi.Features.Discovery;
using IHFiction.SharedKernel.DataShaping;
using IHFiction.SharedKernel.Linking;
using IHFiction.SharedKernel.Pagination;

using Microsoft.AspNetCore.Http;

namespace IHFiction.UnitTests.Features.Discovery;

public class ListAuthorsShapingTests
{
    [Fact]
    public void WithLinks_And_ShapeData_Flattens_LinkedPagedCollection()
    {
        // Arrange - create a couple of ListAuthorsItem instances
        ListAuthors.ListAuthorsItem item1 = new(Ulid.NewUlid(), "Alice", null, "bio1", DateTime.UtcNow, DateTime.UtcNow, 2, 1);
        ListAuthors.ListAuthorsItem item2 = new(Ulid.NewUlid(), "Bob", null, "bio2", DateTime.UtcNow, DateTime.UtcNow, 3, 2);

        // Build a simple IQueryable over the items
        IQueryable<ListAuthors.ListAuthorsItem> items = new[] { item1, item2 }.AsQueryable();

        // Create a paged collection wrapper (TotalCount = 2, page=1, pageSize=10)
        PagedCollection<ListAuthors.ListAuthorsItem> paged = new(items, 2, 1, 10);

        // Construct Linked<item> for each item and a collection-level links list
        IQueryable<Linked<ListAuthors.ListAuthorsItem>> itemLinksQueryable = items.Select(static e => new Linked<ListAuthors.ListAuthorsItem>(
            e,
            new[] { new LinkItem($"/authors/{e.Id}", "self", HttpMethods.Get) }
        ));

        LinkItem[] collectionLinks = [new LinkItem("/authors", "self", HttpMethods.Get)];

        LinkedPagedCollection<ListAuthors.ListAuthorsItem> linked = new(
            itemLinksQueryable,
            paged.TotalCount,
            paged.CurrentPage,
            paged.PageSize,
            collectionLinks);

        // Act - shape the linked paged collection. Use the object-based overload so root-level LinkedPagedCollection is shaped as an object
        ExpandoObject shaped = DataShapingService.ShapeData(linked, null);
        IDictionary<string, object?> dict = shaped;

        // Assert - collection-level properties exist
        dict.Should().ContainKey("Data");
        dict.Should().ContainKey("TotalCount");
        dict.Should().ContainKey("CurrentPage");
        dict.Should().ContainKey("PageSize");
        // collection-level links may be named "links" (flattening) or "Links" (collection property)
        (dict.ContainsKey("links") || dict.ContainsKey("Links")).Should().BeTrue();

        // Assert - Data is an enumerable of shaped items
        IEnumerable<object>? data = dict["Data"] as IEnumerable<object>;
        data.Should().NotBeNull();
        List<object> dataList = [.. data!];
        dataList.Should().HaveCount(2);

        // Each item should be an ExpandoObject with item properties and links
        foreach (object obj in dataList)
        {
            IDictionary<string, object?> itemDict = (IDictionary<string, object?>)obj!;
            itemDict.Should().ContainKey("Id");
            itemDict.Should().ContainKey("Name");
            itemDict.Should().ContainKey("links");
            IEnumerable<LinkItem> itemLinks = (IEnumerable<LinkItem>)itemDict["links"]!;
            itemLinks.Should().ContainSingle();
        }

        // verify collection-level links content
        object? collectionLinksObj = dict.ContainsKey("links") ? dict["links"] : dict["Links"];
        collectionLinksObj.Should().BeAssignableTo<IEnumerable<LinkItem>>();
        List<LinkItem> collLinks = [.. (IEnumerable<LinkItem>)collectionLinksObj!];
        collLinks.Should().ContainSingle();
    }

    [Fact]
    public void ShapeData_WithItemFields_PreservesEnvelopeAndShapesEachItem()
    {
        ListAuthors.ListAuthorsItem item = new(
            Ulid.NewUlid(), "Alice", null, "bio", DateTime.UtcNow, DateTime.UtcNow, 2, 1);
        Linked<ListAuthors.ListAuthorsItem> linkedItem = new(
            item,
            [new LinkItem($"/authors/{item.Id}", "self", HttpMethods.Get)]);
        LinkedPagedCollection<ListAuthors.ListAuthorsItem> linked = new(
            new[] { linkedItem }.AsQueryable(),
            1,
            1,
            10,
            [new LinkItem("/authors", "self", HttpMethods.Get)]);

        ExpandoObject shaped = DataShapingService.ShapeData(linked, "id,name");
        IDictionary<string, object?> envelope = shaped;

        envelope.Should().ContainKeys("Data", "TotalCount", "CurrentPage", "PageSize", "TotalPages");
        object shapedItem = ((IEnumerable<object>)envelope["Data"]!).Single();
        IDictionary<string, object?> fields = (IDictionary<string, object?>)shapedItem;
        fields.Keys.Should().BeEquivalentTo("Id", "Name", "links");
    }
}

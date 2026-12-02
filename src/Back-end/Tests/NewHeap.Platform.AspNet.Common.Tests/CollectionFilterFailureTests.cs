using AwesomeAssertions;
using NewHeap.Platform.Common.Attributes;
using NewHeap.Platform.Common.Exceptions;
using NewHeap.Platform.Common.Models;
using NewHeap.Platform.Common.Services;
using NewHeap.Platform.Mapping;
using NSubstitute;
using Xunit;

namespace NewHeap.Platform.AspNet.Common.Tests;

/// <summary>
/// A filter that collection processing cannot run fails before the query with a safe failure code,
/// on the attribute-based and on the options-based path, at the top and inside <c>Ands</c> and
/// <c>Ors</c>, instead of leaving an empty predicate that fails as a <c>500</c>. The failed result
/// carries the code as the error's name and its translation key as the message.
/// </summary>
public sealed class CollectionFilterFailureTests
{
    private static readonly IQueryable<Row> Rows = new[]
    {
        new Row { Name = "first", Rank = 1, Active = true }
    }.AsQueryable();

    public static TheoryData<string, FilterCollectionRequestModel> Failures => new()
    {
        { NhCollectionFailureCodes.InvalidFilterOperator, Filter("name", "EQUALS", "first") },
        { NhCollectionFailureCodes.InvalidFilterOperator, Filter("name", "NOT  LIKE", "f%") },
        { NhCollectionFailureCodes.InvalidFilterOperator, Nested(Filter("name", "LIKE", "f%"), Filter("rank", "BETWEEN", 1)) },
        { NhCollectionFailureCodes.InvalidFilterOperator, Filter("rank", "LIKE", "1") },
        { NhCollectionFailureCodes.InvalidFilterOperator, Filter("rank", "NOT LIKE", "1") },
        { NhCollectionFailureCodes.InvalidFilterOperator, Filter("active", ">", true) },
        { NhCollectionFailureCodes.InvalidFilterOperator, Filter("name", ">=", "b") },
        { NhCollectionFailureCodes.InvalidFilter, Filter("name", " ", "first") },
        { NhCollectionFailureCodes.InvalidFilter, Filter("", "==", "first") },
        { NhCollectionFailureCodes.InvalidFilter, Nested(Filter("name", "==", "first"), null) },
        { NhCollectionFailureCodes.InvalidFilterField, Filter("secret", "==", "x") },
        { NhCollectionFailureCodes.InvalidFilterField, Nested(Filter("name", "==", "first"), Filter("secret", "==", "x")) },
        { NhCollectionFailureCodes.InvalidFilterValue, Filter("rank", "==", "first") },
        { NhCollectionFailureCodes.InvalidFilterValue, Filter("rank", "==", null) },
        { NhCollectionFailureCodes.InvalidFilterValue, Filter("rank", "IN", null) },
        { NhCollectionFailureCodes.InvalidFilterValue, Filter("rank", "NOT IN", "1,two") }
    };

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task An_invalid_filter_fails_with_its_code_on_both_paths(string code, FilterCollectionRequestModel filter)
    {
        var service = new CollectionProcessingService(Substitute.For<IMapper>());

        var attributePath = () => service.GetCollectionResultModelAsync<Row, Row>(
            Request(filter),
            Rows,
            resultQueryableFunc: null,
            asNoTracking: true,
            cancellationToken: default);
        var optionsPath = () => service.GetCollectionResultModelAsync<Row, Row>(
            Request(filter),
            Rows,
            options => { },
            resultQueryableFunc: null,
            asNoTracking: true,
            cancellationToken: default);

        (await attributePath.Should().ThrowAsync<InvalidFilterCollectionResultException>()).Which.Code.Should().Be(code);
        (await optionsPath.Should().ThrowAsync<InvalidFilterCollectionResultException>()).Which.Code.Should().Be(code);
    }

    [Fact]
    public async Task A_configured_key_still_needs_an_operator_the_runtime_knows()
    {
        var service = new CollectionProcessingService(Substitute.For<IMapper>());

        var configured = () => service.GetCollectionResultModelAsync<Row, Row>(
            Request(Filter("label", "CONTAINS", "f")),
            Rows,
            options => options.WithFilterable("label", row => row.Name),
            resultQueryableFunc: null,
            asNoTracking: true,
            cancellationToken: default);

        (await configured.Should().ThrowAsync<InvalidFilterCollectionResultException>())
            .Which.Code.Should().Be(NhCollectionFailureCodes.InvalidFilterOperator);
    }

    [Fact]
    public void The_failed_result_names_the_code_and_carries_its_translation_key()
    {
        var exception = new InvalidFilterCollectionResultException(
            NhCollectionFailureCodes.InvalidFilterOperator,
            "Invalid operator 'EQUALS'");

        var result = exception.ToTaskResult<CollectionResultModel<Row>>();

        result.Success.Should().BeFalse();
        var error = result.GetResultItems().Should().ContainSingle().Subject;
        error.Name.Should().Be("collection-invalid-filter-operator");
        error.ErrorMessages.Should().ContainSingle()
            .Which.ToString().Should().Be("nh-common.collection.invalid-filter-operator");
        exception.MessageKey.Should().Be("nh-common.collection.invalid-filter-operator");
        new InvalidFilterCollectionResultException("legacy").Code.Should().Be(NhCollectionFailureCodes.InvalidFilter);
        NhCollectionFailureCodes.MessageKey(NhCollectionFailureCodes.InvalidFilterValue)
            .Should().Be("nh-common.collection.invalid-filter-value");
    }

    private static CollectionRequestModel Request(FilterCollectionRequestModel filter)
    {
        return new CollectionRequestModel { Page = 1, ItemsPerPage = 20, Filter = [filter] };
    }

    private static FilterCollectionRequestModel Filter(string key, string @operator, object? value)
    {
        return new FilterCollectionRequestModel { Key = key, Operator = @operator, Value = value };
    }

    private static FilterCollectionRequestModel Nested(FilterCollectionRequestModel root, FilterCollectionRequestModel? child)
    {
        root.Ands = [child!];
        return root;
    }

    public sealed class Row
    {
        [Filterable]
        public string Name { get; set; } = "";

        [Filterable]
        public int Rank { get; set; }

        [Filterable]
        public bool Active { get; set; }

        public string Secret { get; set; } = "";
    }
}

using System.Reflection;
using TSQR.Common.Persistence;

namespace TSQR.Common.Persistence.Tests;

public class SqlRepositoryIdConversionTests
{
    private sealed class PlainRepo() : SqlRepository<PlainIdEntity, int>(new StubSession())
    {
        protected override string TableName => "plain";
        protected override IReadOnlyDictionary<string, object?> GetColumnValues(PlainIdEntity entity) =>
            new Dictionary<string, object?>();
        protected override PlainIdEntity Map(IReadOnlyDictionary<string, object?> row) => new(0);

        public object ParamFor(int id) => ToIdParameter(id);
        public int FromValue(object value) => FromIdValue(value);
    }

    private sealed class TypedRepo() : SqlRepository<TypedIdEntity, WidgetId>(new StubSession())
    {
        protected override string TableName => "typed";
        protected override IReadOnlyDictionary<string, object?> GetColumnValues(TypedIdEntity entity) =>
            new Dictionary<string, object?>();
        protected override TypedIdEntity Map(IReadOnlyDictionary<string, object?> row) => new(new WidgetId(0));

        protected override object ToIdParameter(WidgetId id) => id.Value;
        protected override WidgetId FromIdValue(object value) => new(Convert.ToInt32(value));

        public object ParamFor(WidgetId id) => ToIdParameter(id);
        public WidgetId FromValue(object value) => FromIdValue(value);
    }

    private sealed class DefaultTypedRepo() : SqlRepository<TypedIdEntity, WidgetId>(new StubSession())
    {
        protected override string TableName => "typed";
        protected override IReadOnlyDictionary<string, object?> GetColumnValues(TypedIdEntity entity) =>
            new Dictionary<string, object?>();
        protected override TypedIdEntity Map(IReadOnlyDictionary<string, object?> row) => new(new WidgetId(0));

        public object ParamFor(WidgetId id) => ToIdParameter(id);
    }

    [Fact]
    public void ToIdParameter_ForIntegerId_ReturnsValue()
    {
        Assert.Equal(7, new DefaultTypedRepo().ParamFor(new WidgetId(7)));
    }

    [Fact]
    public void ToIdParameter_ForPlainInt_ReturnsId()
    {
        Assert.Equal(5, new PlainRepo().ParamFor(5));
    }

    [Fact]
    public void FromIdValue_ForPlainInt_ConvertsLong()
    {
        var result = new PlainRepo().FromValue(9L);

        Assert.Equal(9, result);
    }

    [Fact]
    public void IdConversionMethods_AreProtectedVirtual()
    {
        var type = typeof(SqlRepository<,>);
        var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        foreach (var name in new[] { "ToIdParameter", "FromIdValue" })
        {
            var method = type.GetMethod(name, flags);
            Assert.NotNull(method);
            Assert.True(method!.IsFamily);
            Assert.True(method.IsVirtual);
            Assert.False(method.IsFinal);
        }
    }

    [Fact]
    public void TypedIdRepository_CanOverrideConversion()
    {
        var repo = new TypedRepo();

        Assert.Equal(new WidgetId(7), repo.FromValue(7L));
        Assert.Equal(7, repo.ParamFor(new WidgetId(7)));
    }
}

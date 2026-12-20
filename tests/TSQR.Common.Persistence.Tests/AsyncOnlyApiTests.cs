using System.Reflection;
using TSQR.Common.Persistence;

namespace TSQR.Common.Persistence.Tests;

public class AsyncOnlyApiTests
{
    [Fact]
    public void PublicRepositoryAndUnitOfWorkMethods_AreAsync()
    {
        var types = new[] { typeof(SqlRepository<,>), typeof(DapperUnitOfWork), typeof(IDbConnectionFactory) };
        var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly;

        var methods = types
            .SelectMany(t => t.GetMethods(flags))
            .Where(m => !m.IsSpecialName && m.Name != "Dispose")
            .ToList();

        Assert.NotEmpty(methods);
        foreach (var method in methods)
        {
            Assert.EndsWith("Async", method.Name);
            var returnType = method.ReturnType;
            var isAsync = returnType == typeof(Task)
                || returnType == typeof(ValueTask)
                || (returnType.IsGenericType &&
                    (returnType.GetGenericTypeDefinition() == typeof(Task<>)
                     || returnType.GetGenericTypeDefinition() == typeof(ValueTask<>)));
            Assert.True(isAsync, $"{method.DeclaringType!.Name}.{method.Name} returns {returnType}");
        }
    }
}

using TSQR.Common.Exceptions;
using TSQR.Common.Persistence;

namespace TSQR.Common.Persistence.Tests;

public class ConcurrencyConflictExceptionTests
{
    [Fact]
    public void ImplementsIConcurrencyConflictExceptionWithEntityNameAndId()
    {
        var exception = new ConcurrencyConflictException("Widget", "42");

        var conflict = Assert.IsAssignableFrom<IConcurrencyConflictException>(exception);
        Assert.Equal("Widget", conflict.EntityName);
        Assert.Equal("Widget", exception.EntityName);
        Assert.Equal("42", exception.EntityId);
        Assert.IsAssignableFrom<Exception>(exception);
    }
}

using Core.Domain;

namespace Core.Tests;

public sealed class ArchitectureTests
{
    [Fact]
    public void CoreDoesNotReferenceInfrastructure()
    {
        var references = typeof(Order).Assembly.GetReferencedAssemblies();

        Assert.DoesNotContain(references, reference => reference.Name is string name && (name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal) || name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal) || name.StartsWith("Scalar.AspNetCore", StringComparison.Ordinal) || name is "Infrastructure" or "Api" or "Web" or "Cli" or "Contracts"));
    }
}

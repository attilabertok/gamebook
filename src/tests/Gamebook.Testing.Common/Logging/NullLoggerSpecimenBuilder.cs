using AutoFixture.Kernel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Testing.Common.Logging;

internal sealed class NullLoggerSpecimenBuilder : ISpecimenBuilder
{
    public object Create(object request, ISpecimenContext context)
    {
        if (request is Type { IsGenericType: true } type && type.GetGenericTypeDefinition() == typeof(ILogger<>))
        {
            return typeof(NullLogger<>).MakeGenericType(type.GenericTypeArguments)
                .GetField(nameof(NullLogger<object>.Instance))!.GetValue(null)!;
        }

        return new NoSpecimen();
    }
}

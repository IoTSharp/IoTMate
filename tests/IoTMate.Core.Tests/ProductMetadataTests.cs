using IoTMate.Contracts;
using IoTMate.Core;
using Xunit;

namespace IoTMate.Core.Tests;

public sealed class ProductMetadataTests
{
    [Fact]
    public void Current_UsesIoTMatePublicIdentity()
    {
        ProductInfo product = ProductMetadata.Current;

        Assert.Equal("IoTMate", product.Name);
        Assert.Equal("iotmate.net", product.Domain);
        Assert.Equal("0.1.0-dev", product.Version);
        Assert.Equal(ProductMaturity.Planned, product.Maturity);
    }

    [Fact]
    public void DefaultSyncPolicy_RequiresExplicitEnablement()
    {
        Assert.False(SyncPolicy.Default.Enabled);
        Assert.True(SyncPolicy.Default.RequirePreview);
        Assert.True(SyncPolicy.Default.ExcludeSecretsAndModels);
    }
}

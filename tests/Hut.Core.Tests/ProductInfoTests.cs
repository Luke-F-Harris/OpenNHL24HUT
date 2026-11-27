namespace Hut.Core.Tests;

public class ProductInfoTests
{
    [Fact]
    public void Version_is_the_three_part_number_set_in_the_build_without_commit_suffix()
    {
        Assert.Matches(@"^\d+\.\d+\.\d+$", ProductInfo.Version);
        Assert.NotEqual("0.0.0", ProductInfo.Version);
    }
}

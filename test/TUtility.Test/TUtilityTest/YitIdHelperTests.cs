using Xunit;

namespace TUtility.Test.CommonTest;

public class YitIdHelperTests
{
    [Fact]
    public void SetIdGenerator_ShouldInitializeInstance()
    {
        var options = new IdGeneratorOptions { WorkerId = 1 };
        YitIdHelper.SetIdGenerator(options);

        Assert.NotNull(YitIdHelper.IdGenInstance);
    }

    [Fact]
    public void NextId_AfterSetup_ShouldReturnPositiveId()
    {
        var options = new IdGeneratorOptions { WorkerId = 1 };
        YitIdHelper.SetIdGenerator(options);

        var id = YitIdHelper.NextId();
        Assert.True(id > 0);
    }

    [Fact]
    public void NextId_ShouldReturnUniqueIds()
    {
        var options = new IdGeneratorOptions { WorkerId = 1 };
        YitIdHelper.SetIdGenerator(options);

        var ids = new HashSet<long>();
        for (int i = 0; i < 1000; i++)
        {
            ids.Add(YitIdHelper.NextId());
        }

        Assert.Equal(1000, ids.Count);
    }

    [Fact]
    public void NextId_ShouldReturnMonotonicallyIncreasingIds()
    {
        var options = new IdGeneratorOptions { WorkerId = 1 };
        YitIdHelper.SetIdGenerator(options);

        var prev = YitIdHelper.NextId();
        for (int i = 0; i < 100; i++)
        {
            var current = YitIdHelper.NextId();
            Assert.True(current > prev);
            prev = current;
        }
    }
}

namespace BossMod.Tests;

[TestClass]
public sealed class UtilsTest
{
    [TestMethod]
    public void TestIdent()
    {
        Assert.AreEqual("Foo", Utils.StringToIdentifier(" foo? "));

        Assert.AreEqual("Foo\u4EF7", Utils.StringToIdentifier(" foo   \u4EF7 -"));
    }
}

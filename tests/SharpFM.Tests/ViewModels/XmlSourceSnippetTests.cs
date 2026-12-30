using SharpFM.ViewModels;

namespace SharpFM.Tests.ViewModels;

public class XmlSourceSnippetTests
{
    [Theory]
    [InlineData("<root/>", 1, "<root/>")]
    [InlineData("1\n2\n3\n4\n5", 1, "1\n2\n3\n4")]
    [InlineData("1\n2\n3\n4\n5", 5, "2\n3\n4\n5")]
    [InlineData("1\r\n2\r\n3\r\n  4\r\n5\r\n6\r\n7\r\n8\r\n9", 5, "2\r\n3\r\n  4\r\n5\r\n6\r\n7\r\n8")]
    public void Extract_PreservesSourceContext(string xml, int line, string expected) =>
        Assert.Equal(expected, XmlSourceSnippet.Extract(xml, line));
}

using TCS.Core.Helpers;
using Xunit;

namespace TCS.Tests.Helpers;

public class DriveFileIdParserTests
{
    private const string Id = "1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2";

    [Theory]
    [InlineData("https://drive.google.com/file/d/1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2/view?usp=drive_link")]
    [InlineData("https://drive.google.com/file/d/1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2/view?usp=sharing")]
    [InlineData("https://drive.google.com/file/d/1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2/preview")]
    [InlineData("https://drive.google.com/file/d/1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2")]
    [InlineData("https://drive.google.com/file/u/1/d/1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2/view")]
    [InlineData("https://drive.google.com/open?id=1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2")]
    [InlineData("https://drive.google.com/uc?id=1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2&export=download")]
    [InlineData("HTTPS://DRIVE.GOOGLE.COM/file/d/1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2/view")]
    [InlineData("1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2")]
    public void Parse_AcceptsKnownForms(string input)
    {
        Assert.True(DriveFileIdParser.TryParse(input, out var id));
        Assert.Equal(Id, id);
    }

    [Fact]
    public void Parse_TrimsWhitespace()
    {
        Assert.True(DriveFileIdParser.TryParse(
            $"  \n https://drive.google.com/file/d/{Id}/view?usp=drive_link \r\n", out var id));
        Assert.Equal(Id, id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Parse_Empty_ReturnsNullId(string? input)
    {
        Assert.True(DriveFileIdParser.TryParse(input, out var id));
        Assert.Null(id);
    }

    [Fact]
    public void Parse_RejectsFolderUrl()
        => Assert.False(DriveFileIdParser.TryParse($"https://drive.google.com/drive/folders/{Id}", out _));

    [Fact]
    public void Parse_RejectsOtherHost()
        => Assert.False(DriveFileIdParser.TryParse($"https://evil.example.com/file/d/{Id}/view", out _));

    [Fact]
    public void Parse_RejectsNonHttpScheme()
        => Assert.False(DriveFileIdParser.TryParse($"javascript://drive.google.com/file/d/{Id}/view", out _));

    [Fact]
    public void Parse_RejectsIllegalChars()
        => Assert.False(DriveFileIdParser.TryParse("abc def!@#xyz", out _));

    [Fact]
    public void Parse_RejectsTooShort()
        => Assert.False(DriveFileIdParser.TryParse("abc123", out _));

    [Fact]
    public void Parse_RejectsTooLong()
        => Assert.False(DriveFileIdParser.TryParse(new string('a', 65), out _));

    [Fact]
    public void Parse_Accepts64Chars()
    {
        var s = new string('a', 64);
        Assert.True(DriveFileIdParser.TryParse(s, out var id));
        Assert.Equal(s, id);
    }

    // .NET 的 $ 會匹配結尾換行前的位置；query 參數經 URL 解碼後可能夾帶換行，不得被存入
    [Theory]
    [InlineData("https://drive.google.com/open?id=1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2%0A")]
    [InlineData("https://drive.google.com/uc?id=1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2%0D%0A")]
    public void Parse_RejectsEncodedNewlineInQueryId(string input)
        => Assert.False(DriveFileIdParser.TryParse(input, out _));

    // 與前端一致：重複的 id 參數取第一個；參數名不分大小寫
    [Theory]
    [InlineData("https://drive.google.com/open?id=1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2&id=2zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz")]
    [InlineData("https://drive.google.com/open?ID=1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2")]
    public void Parse_QueryId_FirstValue_CaseInsensitiveKey(string input)
    {
        Assert.True(DriveFileIdParser.TryParse(input, out var id));
        Assert.Equal(Id, id);
    }

    [Fact]
    public void ToUrl_Composes()
        => Assert.Equal($"https://drive.google.com/file/d/{Id}/view", DriveFileIdParser.ToUrl(Id));
}

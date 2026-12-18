public class DrillTests
{
    [Theory]
    [InlineData("Eva", "eva@example.com", "Eva")]
    [InlineData("  Eva  ", null, "Eva")]
    [InlineData(null, "adam@example.com", "adam")]
    [InlineData("", "adam@example.com", "adam")]
    [InlineData("   ", "adam@example.com", "adam")]
    [InlineData(null, "no-at-sign", "no-at-sign")]
    [InlineData(null, null, "anonymous")]
    [InlineData("  ", null, "anonymous")]
    public void DisplayName_FallsBackFromNameToEmailToAnonymous(string? name, string? email, string expected)
    {
        Assert.Equal(expected, Users.DisplayName(new UserDto(name, email, null)));
    }

    [Fact]
    public void AgeOrDefault_UsesFallbackOnlyForNull()
    {
        Assert.Equal(30, Users.AgeOrDefault(new UserDto(null, null, 30), 18));
        Assert.Equal(18, Users.AgeOrDefault(new UserDto(null, null, null), 18));
        // 0 je platný věk: `Age > 0 ? … : fallback` nebo GetValueOrDefault() by ho zahodily
        Assert.Equal(0, Users.AgeOrDefault(new UserDto(null, null, 0), 18));
    }

    [Fact]
    public void EmailLength_NullSafeChain()
    {
        Assert.Equal(15, Users.EmailLength(new UserDto(null, "eva@example.com", null)));
        Assert.Equal(0, Users.EmailLength(new UserDto(null, "", null)));
        Assert.Null(Users.EmailLength(new UserDto("Eva", null, null)));
        Assert.Null(Users.EmailLength(null));
    }

    [Fact]
    public void RequireName_Null_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => Users.RequireName(null));
        Assert.Equal("name", ex.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RequireName_Blank_ThrowsArgumentException(string name)
    {
        // přesně ArgumentException, ne ArgumentNullException: hodnota není null, jen prázdná
        var ex = Assert.Throws<ArgumentException>(() => Users.RequireName(name));
        Assert.Equal("name", ex.ParamName);
    }

    [Fact]
    public void RequireName_TrimsValidName()
    {
        Assert.Equal("Eva", Users.RequireName("  Eva "));
    }

    [Fact]
    public void Tags_CreatesStoresAndReusesTheList()
    {
        var byUser = new Dictionary<string, List<string>>();

        var tags = Users.Tags(byUser, "u1");
        tags.Add("admin");

        Assert.True(byUser.ContainsKey("u1"), "nový list ulož do slovníku");
        Assert.Same(tags, Users.Tags(byUser, "u1"));
        Assert.Equal(new[] { "admin" }, byUser["u1"]);
    }

    [Fact]
    public void Tags_ExistingUser_ReturnsTheStoredList()
    {
        List<string> existing = ["ops"];
        var byUser = new Dictionary<string, List<string>> { ["u1"] = existing };

        Assert.Same(existing, Users.Tags(byUser, "u1"));
        Assert.Single(byUser);
    }
}

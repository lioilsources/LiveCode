// Tvar, o kterém Shapes neví: hierarchie recordů není uzavřená, kdokoli přidá potomka.
public sealed record Triangle(double Base, double Height) : Shape;

public class DrillTests
{
    [Fact]
    public void Area_Circle()
    {
        Assert.Equal(Math.PI * 4, Shapes.Area(new Circle(2)), precision: 10);
    }

    [Fact]
    public void Area_Rect()
    {
        Assert.Equal(12.0, Shapes.Area(new Rect(3, 4)));
    }

    [Fact]
    public void Area_UnknownShape_Throws()
    {
        // bez větve `_` by kompilátor varoval CS8509 a za běhu letěla SwitchExpressionException
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => Shapes.Area(new Triangle(1, 2)));
        Assert.Equal("shape", ex.ParamName);
    }

    [Theory]
    [InlineData(0.0, "point")]
    [InlineData(1.5, "circle")]
    public void Name_Circle(double radius, string expected)
    {
        Assert.Equal(expected, Shapes.Name(new Circle(radius)));
    }

    [Theory]
    [InlineData(2.0, 2.0, "square")]
    [InlineData(2.0, 3.0, "rect")]
    [InlineData(0.0, 0.0, "square")]
    public void Name_Rect(double w, double h, string expected)
    {
        Assert.Equal(expected, Shapes.Name(new Rect(w, h)));
    }

    [Fact]
    public void Name_UnknownShape_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Shapes.Name(new Triangle(1, 2)));
    }

    [Theory]
    [InlineData(200, "success")]
    [InlineData(204, "success")]
    [InlineData(299, "success")]
    [InlineData(301, "redirect")]
    [InlineData(400, "client error")]
    [InlineData(404, "not found")]
    [InlineData(422, "client error")]
    [InlineData(499, "client error")]
    [InlineData(500, "server error")]
    [InlineData(599, "server error")]
    [InlineData(600, "unknown")]
    [InlineData(199, "unknown")]
    [InlineData(-1, "unknown")]
    public void Classify_StatusCodes(int status, string expected)
    {
        Assert.Equal(expected, Shapes.Classify(status));
    }
}

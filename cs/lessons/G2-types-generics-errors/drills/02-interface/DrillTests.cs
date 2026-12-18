public class DrillTests
{
    [Fact]
    public void Shapes_ImplementInterface()
    {
        IShape rect = new Rect(2, 3);
        IShape square = new Square(4);
        Assert.Equal(("rect", 6.0), (rect.Name, rect.Area()));
        Assert.Equal(("square", 16.0), (square.Name, square.Area()));
    }

    [Fact]
    public void Rect_UsesDefaultDescribe()
    {
        IShape rect = new Rect(2, 3);
        Assert.Equal("rect: 6", rect.Describe());
    }

    [Fact]
    public void Square_ImplementsDescribeExplicitly()
    {
        IShape square = new Square(4);
        Assert.Equal("square 4x4", square.Describe());

        // explicitní implementace = metoda není veřejná na typu Square, jen přes IShape
        var publicDescribe = typeof(Square).GetMethod("Describe", Type.EmptyTypes);
        Assert.Null(publicDescribe);
    }

    [Fact]
    public void Rect_DoesNotDeclareDescribe()
    {
        // default metoda z interfacu stačí; Rect ji nemá psát znovu
        Assert.DoesNotContain(typeof(Rect).GetMethods(), m => m.Name.EndsWith("Describe"));
    }

    [Fact]
    public void TotalArea_AcceptsListOfConcreteShapes()
    {
        List<Square> squares = [new(1), new(2)];
        // kompiluje se jen s parametrem IEnumerable<IShape> (kovariance), ne s List<IShape>
        Assert.Equal(5.0, Shapes.TotalArea(squares));
        Assert.Equal(11.0, Shapes.TotalArea([new Rect(2, 3), new Square(2), new Rect(1, 1)]));
        Assert.Equal(0.0, Shapes.TotalArea([]));
    }

    [Fact]
    public void Largest_ReturnsFirstOnTie()
    {
        IShape[] shapes = [new Rect(1, 2), new Rect(2, 2), new Square(2), new Rect(1, 4)];
        Assert.Same(shapes[1], Shapes.Largest(shapes));
    }

    [Fact]
    public void Largest_Empty_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => Shapes.Largest([]));
    }
}

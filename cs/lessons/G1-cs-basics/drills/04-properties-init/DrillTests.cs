using System.Reflection;
using System.Runtime.CompilerServices;

public class DrillTests
{
    private static Order NewOrder(params OrderLine[] lines) =>
        new() { Id = "o-1", Customer = "c-1", Lines = lines };

    private static bool IsInitOnly(PropertyInfo property) =>
        property.SetMethod is { } setter
        && setter.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit));

    [Theory]
    [InlineData(nameof(Order.Id))]
    [InlineData(nameof(Order.Customer))]
    public void IdAndCustomer_AreRequiredAndInitOnly(string name)
    {
        var property = typeof(Order).GetProperty(name)!;
        Assert.True(IsInitOnly(property), $"{name}: {{ get; init; }}, ne {{ get; set; }}");
        Assert.NotNull(property.GetCustomAttribute<RequiredMemberAttribute>());
    }

    [Fact]
    public void Lines_DefaultsToEmpty()
    {
        var order = new Order { Id = "o-1", Customer = "c-1" };
        Assert.Empty(order.Lines);
        Assert.Equal(0, order.Total);
    }

    [Fact]
    public void Status_StartsNew_AndHasNoPublicSetter()
    {
        Assert.Equal(OrderStatus.New, NewOrder().Status);
        var setter = typeof(Order).GetProperty(nameof(Order.Status))!.SetMethod;
        Assert.True(setter is null || !setter.IsPublic, "Status mění jen Pay/Cancel: { get; private set; }");
    }

    [Fact]
    public void Total_SumsLines()
    {
        var order = NewOrder(new OrderLine("pen", 2, 1500), new OrderLine("ink", 1, 250));
        Assert.Equal(3250, order.Total);
    }

    [Fact]
    public void Total_IsComputedOnEveryRead_AndHasNoSetter()
    {
        var order = NewOrder(new OrderLine("pen", 2, 1500));
        Assert.Equal(3000, order.Total);
        order.DiscountPercent = 10;
        Assert.Equal(2700, order.Total);   // počítaná property, ne hodnota uložená v konstruktoru
        Assert.Null(typeof(Order).GetProperty(nameof(Order.Total))!.SetMethod);
    }

    [Fact]
    public void Total_DiscountUsesIntegerMath()
    {
        var order = NewOrder(new OrderLine("pen", 1, 999));
        order.DiscountPercent = 50;
        Assert.Equal(499, order.Total);   // 999 * 50 / 100 = 499 (celočíselné dělení)
        order.DiscountPercent = 100;
        Assert.Equal(0, order.Total);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void DiscountPercent_OutOfRange_ThrowsAndKeepsOldValue(int value)
    {
        var order = NewOrder();
        order.DiscountPercent = 20;
        Assert.Throws<ArgumentOutOfRangeException>(() => order.DiscountPercent = value);
        Assert.Equal(20, order.DiscountPercent);
    }

    [Fact]
    public void Pay_FromNew_GoesToPaid_AndCannotPayTwice()
    {
        var order = NewOrder();
        order.Pay();
        Assert.Equal(OrderStatus.Paid, order.Status);
        Assert.Throws<InvalidOperationException>(order.Pay);
        Assert.Throws<InvalidOperationException>(order.Cancel);
        Assert.Equal(OrderStatus.Paid, order.Status);
    }

    [Fact]
    public void Cancel_FromNew_GoesToCancelled_AndCannotBePaid()
    {
        var order = NewOrder();
        order.Cancel();
        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Throws<InvalidOperationException>(order.Pay);
        Assert.Equal(OrderStatus.Cancelled, order.Status);
    }

    [Fact]
    public void Order_IsAClass_AndOrderLine_IsARecord()
    {
        Assert.False(typeof(Order).IsValueType);
        Assert.Equal(new OrderLine("pen", 1, 10), new OrderLine("pen", 1, 10));
    }
}

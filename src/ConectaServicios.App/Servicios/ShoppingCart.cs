namespace ConectaServicios.Cliente;

internal sealed class ShoppingCart
{
    private readonly Dictionary<int,(ProductItem Product,int Quantity)> lines=new();
    internal event Action? Changed;
    internal IReadOnlyCollection<(ProductItem Product,int Quantity)> Lines => lines.Values;
    internal int Count => lines.Values.Sum(x=>x.Quantity);
    internal void Add(ProductItem product, int quantity = 1)
    {
        if(product.MaximumOrderQuantity<1 || quantity<1) return;
        lines.TryGetValue(product.ProductoId,out var current);
        if(current.Quantity>=product.MaximumOrderQuantity) return;
        lines[product.ProductoId]=(product,Math.Min(current.Quantity+quantity,product.MaximumOrderQuantity));
        Changed?.Invoke();
    }
    internal void Set(ProductItem product,int quantity)
    {
        if(quantity<=0) lines.Remove(product.ProductoId);
        else lines[product.ProductoId]=(product,Math.Min(quantity,product.MaximumOrderQuantity));
        Changed?.Invoke();
    }
    internal void RemoveBusiness(int businessId)
    {
        foreach(var id in lines.Where(x=>x.Value.Product.NegocioId==businessId).Select(x=>x.Key).ToArray()) lines.Remove(id);
        Changed?.Invoke();
    }
}

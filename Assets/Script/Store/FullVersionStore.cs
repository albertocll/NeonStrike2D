using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;

// Compra de la versión completa con Unity IAP (Google Play Billing). Al conectar se piden también las
// compras ya hechas, así que reinstalar o cambiar de móvil la recupera sin que el jugador haga nada.
public static class FullVersionStore
{
    public enum State
    {
        Offline,
        Connecting,
        Ready,
        Buying,
        PaymentPending
    }

    private static StoreController store;
    private static Product product;

    public static event Action Changed;

    public static State Current { get; private set; } = State.Offline;

    // Precio en la moneda del jugador, tal como lo da Google Play. Vacío si aún no se conoce.
    // La tienda falsa del editor siempre dice $0.01: ahí se enseña el precio de verdad.
    public static string Price => Application.isEditor ? "2,99 €" : product?.metadata?.localizedPriceString ?? "";

    // Fuera de Android, Unity usa una tienda falsa que regalaría la compra: solo vale en el editor.
    public static bool Supported => Application.platform == RuntimePlatform.Android || Application.isEditor;

    public static async void Connect()
    {
        if (!Supported || Current != State.Offline) return;
        SetState(State.Connecting);

        try
        {
            if (store == null) CreateStore();
            await store.Connect();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Tienda] No se ha podido conectar: {e.Message}");
            SetState(State.Offline);
        }
    }

    public static void Buy()
    {
        if (FullVersion.Owned) return;
        if (Current == State.Offline) Connect(); // sin conexión con la tienda: el toque sirve para reintentar
        if (Current != State.Ready || product == null) return;

        SetState(State.Buying);
        store.PurchaseProduct(product);
    }

    private static void CreateStore()
    {
        store = UnityIAPServices.StoreController();
        store.OnStoreConnected += () => store.FetchProducts(new List<ProductDefinition>
        {
            new ProductDefinition(FullVersion.ProductId, ProductType.NonConsumable)
        });
        store.OnStoreDisconnected += failure => Fail($"Desconectada: {failure.Message}");
        store.OnProductsFetched += OnProductsFetched;
        store.OnProductsFetchFailed += failure => Fail("Google Play no ha devuelto el producto");
        store.OnPurchasesFetched += OnPurchasesFetched;
        store.OnPurchasesFetchFailed += failure => Debug.LogWarning("[Tienda] No se han podido leer las compras anteriores");
        store.OnPurchasePending += OnPurchasePending;
        store.OnPurchaseConfirmed += OnPurchaseConfirmed;
        store.OnPurchaseDeferred += order => { if (Contains(order)) SetState(State.PaymentPending); };
        store.OnPurchaseFailed += OnPurchaseFailed;
    }

    private static void OnProductsFetched(List<Product> products)
    {
        product = products.FirstOrDefault(p => p.definition.id == FullVersion.ProductId);
        if (product == null)
        {
            Fail("Falta el producto en Google Play");
            return;
        }
        SetState(State.Ready);
        store.FetchPurchases();
    }

    // Lo que dice Google Play manda sobre lo guardado: también quita la versión si se devolvió el dinero.
    private static void OnPurchasesFetched(Orders orders)
    {
        FullVersion.SetOwned(orders.ConfirmedOrders.Any(Contains) || orders.PendingOrders.Any(Contains));
        if (Current == State.Ready && orders.DeferredOrders.Any(Contains)) SetState(State.PaymentPending);
    }

    // Pagado pero sin confirmar. Se entrega primero y se confirma después: si no se confirma,
    // Google devuelve el dinero a los tres días.
    private static void OnPurchasePending(PendingOrder order)
    {
        if (Contains(order)) FullVersion.SetOwned(true);
        store.ConfirmPurchase(order);
    }

    private static void OnPurchaseConfirmed(Order order)
    {
        if (order is FailedOrder failed)
            Debug.LogWarning($"[Tienda] Compra sin confirmar: {failed.FailureReason} {failed.Details}");
        SetState(State.Ready);
    }

    private static void OnPurchaseFailed(FailedOrder order)
    {
        if (order.FailureReason != PurchaseFailureReason.UserCancelled)
            Debug.LogWarning($"[Tienda] Compra fallida: {order.FailureReason} {order.Details}");

        SetState(State.Ready);
        // Ya la tenía comprada: se recupera en vez de dejarle con el botón de pagar.
        if (order.FailureReason == PurchaseFailureReason.DuplicateTransaction) store.FetchPurchases();
    }

    private static bool Contains(Order order) =>
        order.CartOrdered.Items().Any(item => item.Product.definition.id == FullVersion.ProductId);

    private static void Fail(string reason)
    {
        Debug.LogWarning($"[Tienda] {reason}");
        SetState(State.Offline);
    }

    private static void SetState(State state)
    {
        Current = state;
        Changed?.Invoke();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        store = null;
        product = null;
        Changed = null;
        Current = State.Offline;
    }
}

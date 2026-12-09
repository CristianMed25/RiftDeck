using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Advertisements;
using UnityEngine.Purchasing;

namespace RiftDeck.Monetizacion
{
    public class MonetizacionManager : MonoBehaviour,
        IUnityAdsInitializationListener, IUnityAdsLoadListener, IUnityAdsShowListener
    {
        public static MonetizacionManager Instancia { get; private set; }

        [Header("Configuración Unity Ads")]
        [SerializeField] string androidGameId = "800497147";
        [SerializeField] string iosGameId = "";
        [SerializeField] bool modoPrueba = true;

        [Header("IDs de Unidades de Anuncio")]
        [SerializeField] string bannerId = "Banner_Android";
        [SerializeField] string rewardedId = "Rewarded_Android";

        [Header("Configuración IAP")]
        public const string ProductoSinAnuncios = "riftdeck_remove_ads";

        private const string PrefSinAnuncios = "RiftDeck_SinAnuncios";
#if UNITY_EDITOR
        private const string PrefIgnorarReciboEnEditor = "RiftDeck.EditorIgnorarReciboSinAnuncios";
#endif
        public bool SinAnuncios { get; private set; }

        private PurchasingController purchasingController;
        private string nombreTienda;
        private bool productoSinAnunciosDisponible;
        private Action alCompletarRecompensa;
        private bool rewardedCargado;
#if UNITY_EDITOR
        private bool ignorarRestauracionCompraEnEditor;
        private bool compraSolicitadaEnEditor;
#endif

        public event Action AlCambiarEstadoAnuncios;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void CrearInstanciaSiHaceFalta()
        {
            if (Instancia != null) return;
            var objeto = new GameObject(nameof(MonetizacionManager));
            objeto.AddComponent<MonetizacionManager>();
        }

        void Awake()
        {
            if (Instancia != null && Instancia != this)
            {
                Destroy(gameObject);
                return;
            }
            Instancia = this;
            DontDestroyOnLoad(gameObject);
#if UNITY_EDITOR
            ignorarRestauracionCompraEnEditor = UnityEditor.EditorPrefs.GetBool(PrefIgnorarReciboEnEditor, false);
            compraSolicitadaEnEditor = false;
#endif

            // Cargar estado guardado de compra única
            SinAnuncios = PlayerPrefs.GetInt(PrefSinAnuncios, 0) == 1;
#if UNITY_EDITOR
            if (ignorarRestauracionCompraEnEditor)
                SinAnuncios = false;
#endif

            InicializarAds();
            InicializarIAP();
        }

        // ==========================================
        // 1. INICIALIZACIÓN DE ADS E IAP
        // ==========================================

        private void InicializarAds()
        {
            string gameId = (Application.platform == RuntimePlatform.IPhonePlayer) ? iosGameId : androidGameId;
            if (string.IsNullOrWhiteSpace(gameId))
            {
                Debug.LogWarning("MonetizacionManager: falta el Game ID de Unity Ads para esta plataforma.");
                return;
            }
            if (!Advertisement.isInitialized && Advertisement.isSupported)
            {
                Advertisement.Initialize(gameId, modoPrueba, this);
            }
        }

        private async void InicializarIAP()
        {
            try
            {
                nombreTienda = UnityIAPServices.GetDefaultStore();
                purchasingController = new PurchasingController(nombreTienda);

                purchasingController.OnStoreConnected += AlConectarTienda;
                purchasingController.OnStoreDisconnected += AlDesconectarTienda;
                purchasingController.OnProductsFetched += AlObtenerProductos;
                purchasingController.OnProductsFetchFailed += AlFallarObtencionProductos;
                purchasingController.OnPurchasesFetched += AlObtenerCompras;
                purchasingController.OnPurchasesFetchFailed += AlFallarObtencionCompras;
                purchasingController.OnPurchasePending += AlCompraPendiente;
                purchasingController.OnPurchaseConfirmed += AlConfirmarCompra;
                purchasingController.OnPurchaseFailed += AlFallarCompra;
                purchasingController.OnPurchaseDeferred += AlDiferirCompra;

                await purchasingController.Connect(nombreTienda);
            }
            catch (Exception excepcion)
            {
                Debug.LogError($"MonetizacionManager: no se pudo inicializar Unity IAP. {excepcion}", this);
            }
        }

        private void AlConectarTienda(string tienda)
        {
            if (tienda != nombreTienda) return;

            var productos = new List<ProductDefinition>
            {
                new ProductDefinition(ProductoSinAnuncios, ProductType.NonConsumable)
            };
            purchasingController.FetchProducts(productos, tienda);
        }

        private void AlDesconectarTienda(string tienda, StoreConnectionFailureDescription fallo)
        {
            Debug.LogWarning($"MonetizacionManager: se perdió la conexión con {tienda}. {fallo}", this);
        }

        private void AlObtenerProductos(string tienda, List<Product> productos)
        {
            if (tienda != nombreTienda) return;

            productoSinAnunciosDisponible = productos.Any(
                producto => producto.definition.id == ProductoSinAnuncios);
            if (!productoSinAnunciosDisponible)
            {
                Debug.LogWarning($"MonetizacionManager: el catálogo no contiene {ProductoSinAnuncios}.", this);
                return;
            }

            purchasingController.FetchPurchases(tienda);
        }

        private void AlFallarObtencionProductos(string tienda, ProductFetchFailed fallo)
        {
            Debug.LogError($"MonetizacionManager: no se pudieron obtener los productos de {tienda}. {fallo}", this);
        }

        private void AlObtenerCompras(string tienda, Orders compras)
        {
            if (tienda != nombreTienda) return;

            foreach (var compra in compras.ConfirmedOrders)
            {
                if (ContieneProductoSinAnuncios(compra))
                    AplicarCompraSinAnunciosDesdeIAP(false);
            }
        }

        private void AlFallarObtencionCompras(string tienda, PurchasesFetchFailureDescription fallo)
        {
            Debug.LogWarning($"MonetizacionManager: no se pudieron consultar compras existentes en {tienda}. {fallo}", this);
        }

        private void AlCompraPendiente(string tienda, PendingOrder compra)
        {
            if (ContieneProductoSinAnuncios(compra))
                AplicarCompraSinAnunciosDesdeIAP(true);

            purchasingController.ConfirmPurchase(compra);
        }

        private void AlConfirmarCompra(string tienda, Order compra)
        {
            if (compra is FailedOrder compraFallida)
            {
                Debug.LogError(
                    $"MonetizacionManager: no se pudo confirmar la compra. {compraFallida.FailureReason}: {compraFallida.Details}",
                    this);
                return;
            }

            if (ContieneProductoSinAnuncios(compra))
                AplicarCompraSinAnunciosDesdeIAP(true);
        }

        private void AlFallarCompra(string tienda, FailedOrder compraFallida)
        {
            Debug.LogWarning(
                $"MonetizacionManager: compra fallida ({compraFallida.FailureReason}): {compraFallida.Details}",
                this);
#if UNITY_EDITOR
            compraSolicitadaEnEditor = false;
#endif
        }

        private void AlDiferirCompra(string tienda, DeferredOrder compra)
        {
            Debug.Log($"MonetizacionManager: la compra requiere aprobación adicional. {compra}", this);
        }

        private bool ContieneProductoSinAnuncios(Order compra)
        {
            foreach (var item in compra.CartOrdered.Items())
            {
                if (item.Product.definition.id == ProductoSinAnuncios)
                    return true;
            }

            return false;
        }

        private void AplicarCompraSinAnunciosDesdeIAP(bool compraSolicitada)
        {
#if UNITY_EDITOR
            if (ignorarRestauracionCompraEnEditor && (!compraSolicitada || !compraSolicitadaEnEditor))
            {
                Debug.Log(
                    "MonetizacionManager: se ignoró una compra anterior tras resetearla para pruebas en el Editor.",
                    this);
                return;
            }

            if (compraSolicitadaEnEditor)
            {
                ignorarRestauracionCompraEnEditor = false;
                compraSolicitadaEnEditor = false;
                UnityEditor.EditorPrefs.DeleteKey(PrefIgnorarReciboEnEditor);
            }
#endif
            ActivarModoSinAnuncios();
        }

        public void OnInitializationComplete()
        {
            if (!SinAnuncios)
            {
                MostrarBannerInferior();
            }
            CargarRewarded();
        }

        public void OnInitializationFailed(UnityAdsInitializationError error, string message)
        {
            Debug.LogError($"MonetizacionManager: Error iniciando Ads ({error}): {message}");
        }

        // ==========================================
        // 2. BARRA INFERIOR DE ANUNCIOS (BANNER)
        // ==========================================

        public void MostrarBannerInferior()
        {
            if (SinAnuncios) return;

            Advertisement.Banner.SetPosition(BannerPosition.BOTTOM_CENTER);
            BannerLoadOptions loadOptions = new BannerLoadOptions
            {
                loadCallback = () => Advertisement.Banner.Show(bannerId),
                errorCallback = (msg) => Debug.LogWarning($"Error cargando banner: {msg}")
            };
            Advertisement.Banner.Load(bannerId, loadOptions);
        }

        public void OcultarBanner()
        {
            Advertisement.Banner.Hide();
        }

        // ==========================================
        // 3. ANUNCIO RECOMPENSADO (DUPLICAR MONEDAS)
        // ==========================================

        public void CargarRewarded()
        {
            rewardedCargado = false;
            Advertisement.Load(rewardedId, this);
        }

        public void MostrarAnuncioParaDuplicar(Action onRecompensaOtorgada)
        {
            // Si el jugador compró "Eliminar Anuncios", otorga el beneficio directo sin video
            if (SinAnuncios)
            {
                onRecompensaOtorgada?.Invoke();
                return;
            }

            if (rewardedCargado)
            {
                alCompletarRecompensa = onRecompensaOtorgada;
                Advertisement.Show(rewardedId, this);
            }
            else
            {
                Debug.LogWarning("MonetizacionManager: El anuncio recompensado aún no está listo.");
                CargarRewarded();
            }
        }

        public void OnUnityAdsAdLoaded(string placementId)
        {
            if (placementId == rewardedId) rewardedCargado = true;
        }

        public void OnUnityAdsShowComplete(string placementId, UnityAdsShowCompletionState showCompletionState)
        {
            if (placementId == rewardedId)
            {
                var recompensa = alCompletarRecompensa;
                alCompletarRecompensa = null;
                if (showCompletionState == UnityAdsShowCompletionState.COMPLETED)
                    recompensa?.Invoke();
                CargarRewarded();
            }
        }

        public void OnUnityAdsFailedToLoad(string placementId, UnityAdsLoadError error, string message) { }
        public void OnUnityAdsShowFailure(string placementId, UnityAdsShowError error, string message)
        {
            if (placementId != rewardedId) return;
            alCompletarRecompensa = null;
            Debug.LogWarning($"MonetizacionManager: no se pudo mostrar el anuncio recompensado. {message}");
            CargarRewarded();
        }
        public void OnUnityAdsShowStart(string placementId) { }
        public void OnUnityAdsShowClick(string placementId) { }

        // ==========================================
        // 4. COMPRA ÚNICA: ELIMINAR TODOS LOS ANUNCIOS
        // ==========================================

        public void ComprarEliminarAnuncios()
        {
            if (SinAnuncios) return;
            if (purchasingController != null && productoSinAnunciosDisponible)
            {
#if UNITY_EDITOR
                compraSolicitadaEnEditor = true;
#endif
                purchasingController.PurchaseProduct(ProductoSinAnuncios, nombreTienda);
                return;
            }
            Debug.LogWarning("MonetizacionManager: la tienda aún no está inicializada; no se puede iniciar la compra.");
        }

        private void ActivarModoSinAnuncios()
        {
            if (SinAnuncios) return;

            SinAnuncios = true;
            PlayerPrefs.SetInt(PrefSinAnuncios, 1);
            PlayerPrefs.Save();

            OcultarBanner();
            AlCambiarEstadoAnuncios?.Invoke();
        }

        /// <summary>Restaura la compra no consumible desde la tienda de la plataforma.</summary>
        public void RestaurarCompras()
        {
#if UNITY_EDITOR
            Debug.LogWarning(
                $"MonetizacionManager: RestaurarCompras() no revierte la compra local. Estado SinAnuncios={SinAnuncios}; " +
                "para habilitar anuncios usa la acción RESET (EDITOR) de Tienda.",
                this);
#elif UNITY_ANDROID || UNITY_IOS
            if (purchasingController == null || string.IsNullOrEmpty(nombreTienda))
            {
                Debug.LogWarning("MonetizacionManager: la tienda aún no está inicializada; no se pueden restaurar compras.", this);
                return;
            }

            purchasingController.RestoreTransactions((tienda, exito, error) =>
            {
                if (exito) Debug.Log($"MonetizacionManager: restauración de compras completada en {tienda}.", this);
                else Debug.LogWarning($"MonetizacionManager: no se pudieron restaurar las compras en {tienda}. {error}", this);
            }, nombreTienda);
#else
            Debug.Log("MonetizacionManager: restaurar compras solo está disponible en Android e iOS.", this);
#endif
        }

#if UNITY_EDITOR
        /// <summary>Restablece la compra para probar el flujo de anuncios en el Editor.</summary>
        [ContextMenu("Pruebas/Resetear compra eliminar anuncios")]
        public void ResetearCompraEnEditor()
        {
            ignorarRestauracionCompraEnEditor = true;
            compraSolicitadaEnEditor = false;
            UnityEditor.EditorPrefs.SetBool(PrefIgnorarReciboEnEditor, true);
            PlayerPrefs.DeleteKey(PrefSinAnuncios);
            PlayerPrefs.Save();
            SinAnuncios = false;

            AlCambiarEstadoAnuncios?.Invoke();
            MostrarBannerInferior();
            Debug.Log("MonetizacionManager: compra de eliminar anuncios restablecida para pruebas.", this);
        }
#endif

        void OnDestroy()
        {
            if (purchasingController != null)
            {
                purchasingController.OnStoreConnected -= AlConectarTienda;
                purchasingController.OnStoreDisconnected -= AlDesconectarTienda;
                purchasingController.OnProductsFetched -= AlObtenerProductos;
                purchasingController.OnProductsFetchFailed -= AlFallarObtencionProductos;
                purchasingController.OnPurchasesFetched -= AlObtenerCompras;
                purchasingController.OnPurchasesFetchFailed -= AlFallarObtencionCompras;
                purchasingController.OnPurchasePending -= AlCompraPendiente;
                purchasingController.OnPurchaseConfirmed -= AlConfirmarCompra;
                purchasingController.OnPurchaseFailed -= AlFallarCompra;
                purchasingController.OnPurchaseDeferred -= AlDiferirCompra;
            }

            if (Instancia == this)
                Instancia = null;
        }
    }
}
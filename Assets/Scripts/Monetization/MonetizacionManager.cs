using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Advertisements;
using UnityEngine.Purchasing;

namespace RiftDeck.Monetizacion
{
    public enum EstadoAnuncioRecompensado
    {
        Cargando,
        Mostrando,
        Reintentar
    }

    public class MonetizacionManager : MonoBehaviour,
        IUnityAdsInitializationListener, IUnityAdsLoadListener, IUnityAdsShowListener
    {
        const int MaxReintentosCargaRewarded = 1;
        const float EsperaReintentoRewarded = 2f;

        public static MonetizacionManager Instancia { get; private set; }

        [Header("Configuración Unity Ads")]
        [SerializeField] string androidGameId = "800497147";
        [SerializeField] string iosGameId = "";
        [SerializeField] bool modoPrueba = true;
        [Header("Modo de pruebas")]
        [Tooltip("Inicia con anuncios activos e ignora compras anteriores en Editor/Development Build. Las compras iniciadas durante la sesión sí se aplican.")]
        [SerializeField] bool iniciarConAnunciosEnPruebas = true;

        [Header("IDs de Unidades de Anuncio")]
        [SerializeField] string bannerId = "BP_Banner_Android";
        [Tooltip("Placement ID exacto configurado en Unity Ads Dashboard para el Game ID de la plataforma activa (Android: 800497147).")]
        [SerializeField] string rewardedId = "BP_Rewarded_Android";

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
        private bool rewardedCargando;
        private bool rewardedMostrandose;
        private bool adsInicializando;
        private bool compraSolicitadaEnSesion;
        private int intentosCargaRewarded;
        private Coroutine reintentoCargaRewarded;
#if UNITY_EDITOR
        private bool ignorarRestauracionCompraEnEditor;
#endif

        public event Action AlCambiarEstadoAnuncios;
        public event Action<EstadoAnuncioRecompensado> AlCambiarEstadoAnuncioRecompensado;

        bool ForzarModoConAnunciosEnPruebas
        {
            get => (Application.isEditor || Debug.isDebugBuild) && iniciarConAnunciosEnPruebas;
        }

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
#endif

            // Cargar estado guardado de compra única
            SinAnuncios = !ForzarModoConAnunciosEnPruebas &&
                PlayerPrefs.GetInt(PrefSinAnuncios, 0) == 1;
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

        private bool InicializarAds()
        {
            string gameId = (Application.platform == RuntimePlatform.IPhonePlayer) ? iosGameId : androidGameId;
            if (string.IsNullOrWhiteSpace(gameId))
            {
                Debug.LogWarning("MonetizacionManager: falta el Game ID de Unity Ads para esta plataforma.");
                return false;
            }
            if (!Advertisement.isSupported)
            {
                Debug.LogWarning("MonetizacionManager: Unity Ads no está disponible en esta plataforma.", this);
                return false;
            }
            if (!Advertisement.isInitialized && !adsInicializando)
            {
                adsInicializando = true;
                try
                {
                    Advertisement.Initialize(gameId, modoPrueba, this);
                }
                catch (Exception excepcion)
                {
                    adsInicializando = false;
                    Debug.LogError($"MonetizacionManager: no se pudo inicializar Unity Ads. {excepcion}", this);
                    return false;
                }
            }
            return Advertisement.isInitialized || adsInicializando;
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
            compraSolicitadaEnSesion = false;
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
            if (ignorarRestauracionCompraEnEditor && (!compraSolicitada || !compraSolicitadaEnSesion))
            {
                Debug.Log(
                    "MonetizacionManager: se ignoró una compra anterior tras resetearla para pruebas en el Editor.",
                    this);
                return;
            }

            if (compraSolicitadaEnSesion)
            {
                ignorarRestauracionCompraEnEditor = false;
                UnityEditor.EditorPrefs.DeleteKey(PrefIgnorarReciboEnEditor);
            }
#endif
            if (ForzarModoConAnunciosEnPruebas && (!compraSolicitada || !compraSolicitadaEnSesion))
            {
                Debug.Log(
                    "MonetizacionManager: se ignoró una compra anterior; el modo de pruebas conserva los anuncios activos.",
                    this);
                return;
            }

            ActivarModoSinAnuncios();
            compraSolicitadaEnSesion = false;
        }

        public void OnInitializationComplete()
        {
            adsInicializando = false;
            if (!SinAnuncios)
            {
                MostrarBannerInferior();
            }
            CargarRewarded();
        }

        public void OnInitializationFailed(UnityAdsInitializationError error, string message)
        {
            adsInicializando = false;
            Debug.LogError($"MonetizacionManager: Error iniciando Ads ({error}): {message}");
            if (alCompletarRecompensa == null) return;

            alCompletarRecompensa = null;
            NotificarEstadoAnuncioRecompensado(EstadoAnuncioRecompensado.Reintentar);
        }

        // ==========================================
        // 2. BARRA INFERIOR DE ANUNCIOS (BANNER)
        // ==========================================

        public void MostrarBannerInferior()
        {
            if (SinAnuncios || !Advertisement.isInitialized) return;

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
            if (reintentoCargaRewarded == null)
                intentosCargaRewarded = 0;
            IntentarCargarRewarded();
        }

        public void MostrarAnuncioParaDuplicar(Action onRecompensaOtorgada)
        {
            // Si el jugador compró "Eliminar Anuncios", otorga el beneficio directo sin video
            if (SinAnuncios)
            {
                onRecompensaOtorgada?.Invoke();
                return;
            }

            if (onRecompensaOtorgada == null)
            {
                Debug.LogWarning("MonetizacionManager: se solicitó un anuncio recompensado sin callback de recompensa.", this);
                return;
            }

            if (rewardedMostrandose || alCompletarRecompensa != null)
            {
                Debug.LogWarning("MonetizacionManager: ya hay una solicitud de anuncio recompensado en curso.", this);
                return;
            }

            alCompletarRecompensa = onRecompensaOtorgada;
            NotificarEstadoAnuncioRecompensado(EstadoAnuncioRecompensado.Cargando);

            if (rewardedCargado)
            {
                MostrarRewardedPendiente();
                return;
            }

            if (!rewardedCargando && reintentoCargaRewarded == null)
                intentosCargaRewarded = 0;
            IntentarCargarRewarded();
        }

        void IntentarCargarRewarded()
        {
            if (rewardedCargado || rewardedCargando || reintentoCargaRewarded != null)
                return;

            if (string.IsNullOrWhiteSpace(rewardedId))
            {
                Debug.LogError("MonetizacionManager: configura el Placement ID recompensado exacto en el Inspector.", this);
                NotificarFalloCargaRewarded();
                return;
            }

            if (!Advertisement.isSupported)
            {
                Debug.LogWarning("MonetizacionManager: no se puede cargar el anuncio recompensado en esta plataforma.", this);
                NotificarFalloCargaRewarded();
                return;
            }

            if (!Advertisement.isInitialized)
            {
                if (!InicializarAds())
                    NotificarFalloCargaRewarded();
                return;
            }

            rewardedCargando = true;
            try
            {
                Advertisement.Load(rewardedId, this);
            }
            catch (Exception excepcion)
            {
                rewardedCargando = false;
                Debug.LogWarning($"MonetizacionManager: excepción al cargar el anuncio recompensado. {excepcion}", this);
                ProgramarReintentoCargaRewarded();
            }
        }

        void MostrarRewardedPendiente()
        {
            if (!rewardedCargado || rewardedMostrandose || alCompletarRecompensa == null)
                return;

            rewardedCargado = false;
            rewardedMostrandose = true;
            NotificarEstadoAnuncioRecompensado(EstadoAnuncioRecompensado.Mostrando);
            try
            {
                Advertisement.Show(rewardedId, this);
            }
            catch (Exception excepcion)
            {
                rewardedMostrandose = false;
                alCompletarRecompensa = null;
                Debug.LogWarning($"MonetizacionManager: excepción al mostrar el anuncio recompensado. {excepcion}", this);
                NotificarEstadoAnuncioRecompensado(EstadoAnuncioRecompensado.Reintentar);
                CargarRewarded();
            }
        }

        void NotificarFalloCargaRewarded()
        {
            if (alCompletarRecompensa == null) return;
            alCompletarRecompensa = null;
            NotificarEstadoAnuncioRecompensado(EstadoAnuncioRecompensado.Reintentar);
        }

        void ProgramarReintentoCargaRewarded()
        {
            if (intentosCargaRewarded < MaxReintentosCargaRewarded)
            {
                intentosCargaRewarded++;
                if (reintentoCargaRewarded == null)
                    reintentoCargaRewarded = StartCoroutine(ReintentarCargaRewarded());
                return;
            }

            intentosCargaRewarded = 0;
            NotificarFalloCargaRewarded();
        }

        IEnumerator ReintentarCargaRewarded()
        {
            yield return new WaitForSecondsRealtime(EsperaReintentoRewarded);
            reintentoCargaRewarded = null;
            IntentarCargarRewarded();
        }

        void NotificarEstadoAnuncioRecompensado(EstadoAnuncioRecompensado estado)
        {
            AlCambiarEstadoAnuncioRecompensado?.Invoke(estado);
        }

        public void OnUnityAdsAdLoaded(string placementId)
        {
            if (placementId != rewardedId) return;

            rewardedCargando = false;
            rewardedCargado = true;
            intentosCargaRewarded = 0;
            if (reintentoCargaRewarded != null)
            {
                StopCoroutine(reintentoCargaRewarded);
                reintentoCargaRewarded = null;
            }
            MostrarRewardedPendiente();
        }

        public void OnUnityAdsShowComplete(string placementId, UnityAdsShowCompletionState showCompletionState)
        {
            if (placementId != rewardedId) return;

            rewardedMostrandose = false;
            var recompensa = alCompletarRecompensa;
            alCompletarRecompensa = null;
            try
            {
                if (showCompletionState == UnityAdsShowCompletionState.COMPLETED)
                    recompensa?.Invoke();
                else
                    NotificarEstadoAnuncioRecompensado(EstadoAnuncioRecompensado.Reintentar);
            }
            finally
            {
                CargarRewarded();
            }
        }

        public void OnUnityAdsFailedToLoad(string placementId, UnityAdsLoadError error, string message)
        {
            if (placementId != rewardedId) return;

            rewardedCargando = false;
            if (error.ToString().Equals("INVALID_ARGUMENT", StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(message) &&
                 message.IndexOf("does not exist", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                string gameId = Application.platform == RuntimePlatform.IPhonePlayer ? iosGameId : androidGameId;
                Debug.LogError(
                    $"MonetizacionManager: Placement ID '{rewardedId}' inválido para el Game ID '{gameId}'. " +
                    "Verifica que el Placement ID coincida exactamente con el configurado en Unity Ads Dashboard. No se reintentará esta configuración.",
                    this);
                NotificarFalloCargaRewarded();
                return;
            }

            Debug.LogWarning(
                $"MonetizacionManager: falló la carga del anuncio recompensado ({error}): {message}",
                this);
            ProgramarReintentoCargaRewarded();
        }

        public void OnUnityAdsShowFailure(string placementId, UnityAdsShowError error, string message)
        {
            if (placementId != rewardedId) return;
            rewardedMostrandose = false;
            alCompletarRecompensa = null;
            Debug.LogWarning($"MonetizacionManager: no se pudo mostrar el anuncio recompensado ({error}): {message}", this);
            NotificarEstadoAnuncioRecompensado(EstadoAnuncioRecompensado.Reintentar);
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
                compraSolicitadaEnSesion = true;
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
            compraSolicitadaEnSesion = false;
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
// Implementación de IServicioRed sobre Firebase (Realtime Database + Auth anónimo).
// El bloque real solo compila cuando defines el símbolo FIREBASE_ENABLED
// (Project Settings → Player → Scripting Define Symbols) tras importar el SDK de Firebase.
// Antes de eso, el proyecto compila con el STUB de más abajo, que avisa qué falta.

#if FIREBASE_ENABLED
using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
using UnityEngine;

namespace RiftDeck.Red
{
    /// <summary>
    /// Matchmaking "buscar partida aleatoria" con Firebase Realtime Database:
    /// autentica anónimo, empareja dos jugadores con una transacción sobre un único hueco
    /// ("emparejamiento") y comparte la sesión (semilla, nombres, arranque) en el nodo
    /// "partidas/{matchId}". El host (autoridad / jugador 1) genera la semilla. Persiste entre
    /// escenas para servir de canal durante toda la partida.
    /// </summary>
    public class ServicioRedFirebase : MonoBehaviour, IServicioRed
    {
        public event Action<string> OnEstado;
        public event Action OnEmparejado;
        public event Action OnJugadorSale;
        public event Action<string> OnDesconectado;
        public event Action<byte[]> OnAccionRecibida;

        FirebaseAuth auth;
        DatabaseReference db;
        DatabaseReference refPartida;
        EventHandler<ValueChangedEventArgs> escucha;

        string uid;
        string nombre = "J";
        string matchId;
        string capturaOponente;
        bool soyHost;
        bool emparejado;
        bool listo;      // Firebase inicializado y sesión iniciada
        bool iniciando;
        double offsetServidorMs;
        double t0Seg;

        public bool Conectado => listo;
        public bool EsAutoridad => soyHost;
        public int JugadoresEnSala => emparejado ? 2 : (refPartida != null ? 1 : 0);
        public double TiempoRed => (NowMs() + offsetServidorMs) / 1000.0;
        public double TiempoInicioPartida => t0Seg;

        static ServicioRedFirebase instancia;

        public static ServicioRedFirebase Obtener()
        {
            if (instancia == null)
            {
                var go = new GameObject("ServicioRedFirebase");
                instancia = go.AddComponent<ServicioRedFirebase>();
                DontDestroyOnLoad(go);
            }
            return instancia;
        }

        public void BuscarPartida(string nombreJugador)
        {
            nombre = string.IsNullOrEmpty(nombreJugador) ? "J" : nombreJugador;
            emparejado = false;
            t0Seg = 0;
            OnEstado?.Invoke("Conectando…");

            if (listo) { Emparejar(); return; }
            if (iniciando) return;
            iniciando = true;
            Inicializar();
        }

        public void Cancelar()
        {
            emparejado = false;
            t0Seg = 0;
            SesionOnline.Reset();
            DesengancharPartida();

            if (soyHost && !string.IsNullOrEmpty(matchId) && db != null)
                db.Child("partidas").Child(matchId).RemoveValueAsync();

            LimpiarHuecoSiEsMio();
            matchId = null;
            soyHost = false;
        }

        public void FijarInicioPartida(double tiempoRed)
        {
            if (!soyHost || refPartida == null) return;
            refPartida.Child("t0").SetValueAsync((long)(tiempoRed * 1000.0));
        }

        public void EnviarAccion(byte[] datos)
        {
            // Reservado para el combate en red (fase siguiente): se publicará en
            // "partidas/{matchId}/acciones". Sin uso en esta fase.
        }

        // --- Inicialización ---

        void Inicializar()
        {
            FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(t =>
            {
                iniciando = false;
                if (t.IsFaulted || t.IsCanceled || t.Result != DependencyStatus.Available)
                {
                    OnDesconectado?.Invoke("Firebase no disponible: " + (t.IsFaulted ? "error" : t.Result.ToString()));
                    return;
                }

                auth = FirebaseAuth.DefaultInstance;
                db = FirebaseDatabase.DefaultInstance.RootReference;

                FirebaseDatabase.DefaultInstance.GetReference(".info/serverTimeOffset").ValueChanged += (s, e) =>
                {
                    if (e.Snapshot != null && e.Snapshot.Value != null)
                        offsetServidorMs = Convert.ToDouble(e.Snapshot.Value);
                };

                auth.SignInAnonymouslyAsync().ContinueWithOnMainThread(ta =>
                {
                    if (ta.IsFaulted || ta.IsCanceled)
                    {
                        OnDesconectado?.Invoke("Autenticación falló");
                        return;
                    }
                    // Identidad de emparejamiento aleatoria por sesión (NO el UID de Firebase):
                    // dos clientes en el mismo PC comparten el UID anónimo (mismo persistentDataPath),
                    // así que un GUID por arranque garantiza que sean jugadores distintos.
                    uid = System.Guid.NewGuid().ToString("N");
                    listo = true;
                    Emparejar();
                });
            });
        }

        // --- Emparejamiento ---

        void Emparejar()
        {
            OnEstado?.Invoke("Buscando rival…");
            capturaOponente = null;

            db.Child("emparejamiento").RunTransaction(datos =>
            {
                var val = datos.Value as Dictionary<string, object>;
                if (val == null || !val.ContainsKey("host") || val["host"] == null)
                {
                    capturaOponente = uid; // seré host
                    datos.Value = new Dictionary<string, object> { { "host", uid } };
                    return TransactionResult.Success(datos);
                }

                string host = val["host"].ToString();
                if (host == uid) return TransactionResult.Success(datos); // ya esperaba

                capturaOponente = host;  // tomo al host que esperaba
                datos.Value = null;      // libero el hueco para el siguiente par
                return TransactionResult.Success(datos);
            }).ContinueWithOnMainThread(t =>
            {
                if (t.IsFaulted || t.IsCanceled)
                {
                    OnDesconectado?.Invoke("Emparejamiento falló");
                    return;
                }

                var snap = t.Result;
                bool quedoMiUid = snap.Exists && snap.Child("host").Value != null
                                  && snap.Child("host").Value.ToString() == uid;

                if (quedoMiUid) { soyHost = true; matchId = uid; CrearComoHost(); }
                else { soyHost = false; matchId = capturaOponente; UnirseComoInvitado(); }
            });
        }

        void CrearComoHost()
        {
            int semilla = UnityEngine.Random.Range(1, 0xFFFFFF);
            int rondas = RiftDeck.UI.ModoPartida.Rondas;
            refPartida = db.Child("partidas").Child(matchId);
            refPartida.UpdateChildrenAsync(new Dictionary<string, object>
            {
                { "host", uid },
                { "nombreHost", nombre },
                { "semilla", semilla },
                { "rondas", rondas },
                { "estado", "esperando" },
                { "creado", ServerValue.Timestamp },
            });
            Enganchar();
            OnEstado?.Invoke("Esperando rival…");
        }

        void UnirseComoInvitado()
        {
            if (string.IsNullOrEmpty(matchId))
            {
                OnDesconectado?.Invoke("No se encontró la sala");
                return;
            }
            refPartida = db.Child("partidas").Child(matchId);
            refPartida.UpdateChildrenAsync(new Dictionary<string, object>
            {
                { "guest", uid },
                { "nombreGuest", nombre },
                { "estado", "listo" },
            });
            Enganchar();
            OnEstado?.Invoke("¡Rival encontrado!");
        }

        void Enganchar()
        {
            DesengancharPartida();
            escucha = (s, e) => AlCambiarPartida(e.Snapshot);
            refPartida.ValueChanged += escucha;
        }

        void DesengancharPartida()
        {
            if (refPartida != null && escucha != null) refPartida.ValueChanged -= escucha;
            escucha = null;
        }

        void AlCambiarPartida(DataSnapshot snap)
        {
            if (snap == null || !snap.Exists)
            {
                if (emparejado) { emparejado = false; OnJugadorSale?.Invoke(); }
                return;
            }

            if (snap.Child("t0").Exists)
                t0Seg = Convert.ToDouble(snap.Child("t0").Value) / 1000.0;

            if (emparejado) return;

            bool completa = snap.Child("host").Exists && snap.Child("guest").Exists && snap.Child("semilla").Exists;
            if (completa) FinalizarEmparejamiento(snap);
        }

        void FinalizarEmparejamiento(DataSnapshot snap)
        {
            emparejado = true;

            int semilla = Convert.ToInt32(snap.Child("semilla").Value);
            int rondas = snap.Child("rondas").Exists
                ? Convert.ToInt32(snap.Child("rondas").Value) : RiftDeck.UI.ModoPartida.Rondas;

            string nombreHost = snap.Child("nombreHost").Exists ? snap.Child("nombreHost").Value.ToString() : "J1";
            string nombreGuest = snap.Child("nombreGuest").Exists ? snap.Child("nombreGuest").Value.ToString() : "J2";

            SesionOnline.Activa = true;
            SesionOnline.EsAutoridad = soyHost;
            SesionOnline.MiIndice = soyHost ? 1 : 2;
            SesionOnline.Semilla = semilla;
            SesionOnline.Rondas = rondas;
            SesionOnline.NombreJ1 = nombreHost;
            SesionOnline.NombreJ2 = nombreGuest;

            RiftDeck.UI.ModoPartida.Semilla = semilla;
            RiftDeck.UI.ModoPartida.Rondas = rondas;

            OnEstado?.Invoke("¡Rival encontrado!");
            OnEmparejado?.Invoke();
        }

        void LimpiarHuecoSiEsMio()
        {
            if (db == null || string.IsNullOrEmpty(uid)) return;
            db.Child("emparejamiento").RunTransaction(datos =>
            {
                var val = datos.Value as Dictionary<string, object>;
                if (val != null && val.ContainsKey("host") && val["host"] != null && val["host"].ToString() == uid)
                    datos.Value = null;
                return TransactionResult.Success(datos);
            });
        }

        static double NowMs() => DateTime.UtcNow.Subtract(new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;

        void OnDestroy() => DesengancharPartida();
    }
}
#else
using System;
using UnityEngine;

namespace RiftDeck.Red
{
    /// <summary>
    /// STUB activo mientras Firebase no esté listo: permite compilar y navegar la UI.
    /// Al pulsar "Buscar partida" informa qué falta. Importa el SDK de Firebase (Auth + Database),
    /// pon google-services.json y añade el símbolo FIREBASE_ENABLED en Scripting Define Symbols
    /// para activar la implementación real de arriba.
    /// </summary>
    public class ServicioRedFirebase : MonoBehaviour, IServicioRed
    {
        public event Action<string> OnEstado;
        public event Action OnEmparejado;
        public event Action OnJugadorSale;
        public event Action<string> OnDesconectado;
        public event Action<byte[]> OnAccionRecibida;

        public bool Conectado => false;
        public bool EsAutoridad => false;
        public int JugadoresEnSala => 0;
        public double TiempoRed => 0;
        public double TiempoInicioPartida => 0;

        static ServicioRedFirebase instancia;

        public static ServicioRedFirebase Obtener()
        {
            if (instancia == null)
            {
                var go = new GameObject("ServicioRedFirebase");
                instancia = go.AddComponent<ServicioRedFirebase>();
                DontDestroyOnLoad(go);
            }
            return instancia;
        }

        public void BuscarPartida(string nombreJugador)
        {
            Debug.LogError("ServicioRedFirebase: Firebase no está activo. Importa el SDK (Auth + Database), " +
                           "añade google-services.json y define FIREBASE_ENABLED en Scripting Define Symbols.");
            OnEstado?.Invoke("Falta configurar Firebase");
            OnDesconectado?.Invoke("Firebase no configurado");
        }

        public void Cancelar() { }
        public void FijarInicioPartida(double tiempoRed) { }
        public void EnviarAccion(byte[] datos) { }

        void IgnorarNoUsados()
        {
            OnEmparejado?.Invoke();
            OnJugadorSale?.Invoke();
            OnAccionRecibida?.Invoke(null);
        }
    }
}
#endif

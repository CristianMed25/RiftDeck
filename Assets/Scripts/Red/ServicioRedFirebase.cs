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
        /// <summary>
        /// Acciones del rival, en el orden en que las mandó. Al suscribirse el primero empieza la
        /// escucha (Firebase reenvía las que ya estaban), y lo que llegue sin nadie suscrito se guarda.
        /// </summary>
        public event Action<byte[]> OnAccionRecibida
        {
            add { onAccion += value; EscucharAcciones(); VaciarPendientes(); }
            remove { onAccion -= value; }
        }
        event Action<byte[]> onAccion;

        // --- acciones del combate en red: partidas/{matchId}/acciones/{jugador}_{n} ---
        DatabaseReference refAcciones;
        EventHandler<ChildChangedEventArgs> escuchaAcciones;
        int seqEnvio, seqEsperada;
        readonly SortedDictionary<int, byte[]> fueraDeOrden = new SortedDictionary<int, byte[]>();
        readonly Queue<byte[]> pendientes = new Queue<byte[]>();
        bool rivalPresente;

        int MiIndice => soyHost ? 1 : 2;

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
            DejarDeEscucharAcciones();
            if (refPartida != null) refPartida.Child("vivo" + MiIndice).RemoveValueAsync();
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
            if (refPartida == null || datos == null) return;
            // Firebase respeta el orden de las escrituras de un mismo cliente; el número
            // de secuencia permite reordenar igual si llegan cambiadas
            string clave = $"{MiIndice}_{seqEnvio++:D6}";
            refPartida.Child("acciones").Child(clave).SetValueAsync(Convert.ToBase64String(datos));
        }

        void EscucharAcciones()
        {
            if (escuchaAcciones != null || refPartida == null || !emparejado) return;
            refAcciones = refPartida.Child("acciones");
            escuchaAcciones = (s, e) => AlLlegarAccion(e.Snapshot);
            refAcciones.ChildAdded += escuchaAcciones;
        }

        void DejarDeEscucharAcciones()
        {
            if (refAcciones != null && escuchaAcciones != null) refAcciones.ChildAdded -= escuchaAcciones;
            refAcciones = null;
            escuchaAcciones = null;
            fueraDeOrden.Clear();
            pendientes.Clear();
        }

        void AlLlegarAccion(DataSnapshot snap)
        {
            if (snap == null || snap.Value == null) return;
            string k = snap.Key;
            int sep = k.IndexOf('_');
            if (sep <= 0 || !int.TryParse(k.Substring(0, sep), out int de) || de == MiIndice) return;
            if (!int.TryParse(k.Substring(sep + 1), out int n) || n < seqEsperada) return;
            fueraDeOrden[n] = Convert.FromBase64String(snap.Value.ToString());
            while (fueraDeOrden.TryGetValue(seqEsperada, out var d))
            {
                fueraDeOrden.Remove(seqEsperada);
                seqEsperada++;
                if (onAccion != null) onAccion(d); else pendientes.Enqueue(d);
            }
        }

        void VaciarPendientes()
        {
            while (onAccion != null && pendientes.Count > 0) onAccion(pendientes.Dequeue());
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
            // Set (no Update): la sala del host reusa su uid, y no deben quedar acciones de otra partida
            refPartida.SetValueAsync(new Dictionary<string, object>
            {
                { "host", uid },
                { "nombreHost", nombre },
                { "semilla", semilla },
                { "rondas", rondas },
                { "estado", "esperando" },
                { "creado", ServerValue.Timestamp },
            });
            // si el host se va mientras espera, la sala desaparece y el siguiente no queda colgado
            refPartida.OnDisconnect().RemoveValue();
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
            ComprobarSalaYUnirse(matchId, 0);
        }

        /// <summary>
        /// El hueco puede tener el uid de un host que ya se fue (cerró la app esperando): antes de
        /// unirse se mira que la sala siga esperando. El host la crea justo después de tomar el
        /// hueco, así que se reintenta unos segundos; si no aparece, se libera el hueco y se busca de nuevo.
        /// </summary>
        void ComprobarSalaYUnirse(string sala, int intento)
        {
            refPartida.GetValueAsync().ContinueWithOnMainThread(t =>
            {
                if (matchId != sala || emparejado) return; // se canceló o cambió mientras tanto
                var snap = t.IsFaulted || t.IsCanceled ? null : t.Result;
                bool esperando = snap != null && snap.Exists && snap.Child("host").Exists
                                 && !snap.Child("guest").Exists
                                 && snap.Child("estado").Value?.ToString() == "esperando";
                if (esperando)
                {
                    refPartida.UpdateChildrenAsync(new Dictionary<string, object>
                    {
                        { "guest", uid },
                        { "nombreGuest", nombre },
                        { "estado", "listo" },
                    });
                    Enganchar();
                    OnEstado?.Invoke("¡Rival encontrado!");
                    return;
                }
                if (intento < 5)
                {
                    System.Threading.Tasks.Task.Delay(1000).ContinueWithOnMainThread(_ => ComprobarSalaYUnirse(sala, intento + 1));
                    return;
                }
                // sala huérfana: se quita ese host del hueco (si sigue ahí) y se vuelve a buscar
                db.Child("emparejamiento").RunTransaction(datos =>
                {
                    var val = datos.Value as Dictionary<string, object>;
                    if (val != null && val.ContainsKey("host") && val["host"]?.ToString() == sala) datos.Value = null;
                    return TransactionResult.Success(datos);
                }).ContinueWithOnMainThread(_ => { if (matchId == sala && !emparejado) { matchId = null; Emparejar(); } });
            });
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

            if (emparejado)
            {
                // presencia: si el rival estuvo y ya no está (cerró la app o perdió la conexión), se fue
                bool vivo = snap.Child("vivo" + (3 - MiIndice)).Exists;
                if (vivo) rivalPresente = true;
                else if (rivalPresente) { rivalPresente = false; emparejado = false; OnJugadorSale?.Invoke(); }
                return;
            }

            bool completa = snap.Child("host").Exists && snap.Child("guest").Exists && snap.Child("semilla").Exists;
            if (completa) FinalizarEmparejamiento(snap);
        }

        void FinalizarEmparejamiento(DataSnapshot snap)
        {
            emparejado = true;
            // la sala ya no se borra sola al desconectarse el host: ahora la presencia la llevan vivo1/vivo2
            if (soyHost) refPartida.OnDisconnect().Cancel();
            seqEnvio = seqEsperada = 0;
            rivalPresente = false;
            DejarDeEscucharAcciones();
            // presencia: Firebase borra "vivoN" solo si este teléfono se desconecta
            var vivo = refPartida.Child("vivo" + (soyHost ? 1 : 2));
            vivo.OnDisconnect().RemoveValue();
            vivo.SetValueAsync(true);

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

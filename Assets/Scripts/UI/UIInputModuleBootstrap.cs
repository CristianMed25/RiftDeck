using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace RiftDeck.UI
{
    /// <summary>
    /// Sustituye módulos UI heredados que aparezcan en escenas o EventSystems dinámicos.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    internal sealed class UIInputModuleBootstrap : MonoBehaviour
    {
        static UIInputModuleBootstrap instancia;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void CrearSupervisor()
        {
            if (instancia != null) return;

            var objeto = new GameObject(nameof(UIInputModuleBootstrap));
            DontDestroyOnLoad(objeto);
            instancia = objeto.AddComponent<UIInputModuleBootstrap>();
        }

        void Update()
        {
            AsegurarInputSystemEnEventSystems();
        }

        static void AsegurarInputSystemEnEventSystems()
        {
            var sistemas = FindObjectsByType<EventSystem>(FindObjectsInactive.Include);

            var sistemaPrincipal = EventSystem.current;
            if (sistemaPrincipal == null || !sistemaPrincipal.isActiveAndEnabled)
            {
                sistemaPrincipal = null;
                foreach (var sistema in sistemas)
                {
                    if (sistema != null && sistema.gameObject.activeInHierarchy)
                    {
                        sistemaPrincipal = sistema;
                        sistemaPrincipal.enabled = true;
                        break;
                    }
                }
            }

            if (sistemaPrincipal == null)
            {
                var objeto = new GameObject("EventSystem");
                sistemaPrincipal = objeto.AddComponent<EventSystem>();
                sistemas = FindObjectsByType<EventSystem>(FindObjectsInactive.Include);
            }

            foreach (var sistema in sistemas)
            {
                if (sistema == null) continue;

                if (sistema != sistemaPrincipal)
                {
                    sistema.enabled = false;
                    if (sistema.gameObject != sistemaPrincipal.gameObject)
                        DeshabilitarModulos(sistema);
                    continue;
                }

                var modulos = sistema.GetComponents<BaseInputModule>();
                InputSystemUIInputModule moduloUI = null;
                foreach (var modulo in modulos)
                {
                    if (modulo is InputSystemUIInputModule moduloSistema && moduloUI == null)
                    {
                        moduloUI = moduloSistema;
                        continue;
                    }

                    // Deshabilitar primero evita lecturas de UnityEngine.Input durante este frame.
                    modulo.enabled = false;
                    Destroy(modulo);
                }

                if (moduloUI == null)
                    moduloUI = sistema.gameObject.AddComponent<InputSystemUIInputModule>();

                if (moduloUI.actionsAsset == null)
                    moduloUI.AssignDefaultActions();
                moduloUI.enabled = true;
            }
        }

        static void DeshabilitarModulos(EventSystem sistema)
        {
            foreach (var modulo in sistema.GetComponents<BaseInputModule>())
            {
                modulo.enabled = false;
                Destroy(modulo);
            }
        }
    }
}

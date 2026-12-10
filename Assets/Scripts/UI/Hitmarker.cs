using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RiftDeck.UI
{
    /// <summary>
    /// El "tic" de acierto de los FPS: las 4 rayitas en diagonal salen grandes (×3), se quedan a ×2
    /// un momento y parpadean antes de irse. Escalas enteras para que siga nítido.
    /// </summary>
    public static class Hitmarker
    {
        public static IEnumerator Animar(Image img)
        {
            var t = img.rectTransform;
            img.color = Color.white;
            t.localScale = Vector3.one * 3;
            yield return new WaitForSeconds(0.05f);
            t.localScale = Vector3.one * 2;
            yield return new WaitForSeconds(0.22f);
            for (int i = 0; i < 2; i++)
            {
                img.enabled = false;
                yield return new WaitForSeconds(0.04f);
                img.enabled = true;
                yield return new WaitForSeconds(0.04f);
            }
            Object.Destroy(img.gameObject);
        }
    }
}

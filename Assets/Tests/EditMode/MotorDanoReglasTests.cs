using System.Collections.Generic;
using NUnit.Framework;
using RiftDeck.Combate.Motor;

namespace RiftDeck.Tests
{
    /// <summary>Reglas que no están en los 38 ejemplos: Ráfaga, cadena entre jugadas y Cebo.</summary>
    public class MotorDanoReglasTests
    {
        static BichoDano Golem() => new BichoDano
        {
            nombre = "Gólem de magma", vidaMax = 180, vida = 180,
            res = new Dictionary<string, double> { { "fuego", 100 }, { "cortante", 50 }, { "hielo", -50 }, { "perforante", -50 } },
        };

        static CartaDano Hechizo(string e, double v, bool rafaga = false) =>
            new CartaDano { nombre = e, valorBase = v, elementos = new List<string> { e }, rafaga = rafaga };

        [Test]
        public void Rafaga_no_suma_eslabon_ni_rompe_la_cadena()
        {
            // Fuego (marca) → Ráfaga de Hielo → Rayo: el Rayo reacciona con la marca de Fuego (Radiactivo) con C = 1.1
            var cadena = new EstadoCadena();
            var cartas = new List<CartaDano> { Hechizo("fuego", 10), Hechizo("hielo", 8, true), Hechizo("rayo", 6) };
            var r = MotorDano.Calcular(cartas, Golem(), null, cadena, null, CatalogoElementos.Nucleo());
            Assert.AreEqual(3, r.golpes.Count);
            // Ráfaga: Hielo solo, C = 1 (la cadena no sube), sin reacción: 8 × 1.5 = 12
            Assert.AreEqual(12, r.golpes[1].valor);
            Assert.IsFalse(r.golpes[1].reacciona);
            // Rayo con 🔥 → Radiactivo: 6 × 1.1 × 0.5 × 1.5 = 4.95 → 5
            Assert.AreEqual(CatalogoElementos.Radiactivo, r.golpes[2].compuesto);
            Assert.AreEqual(5, r.golpes[2].valor);
            Assert.AreEqual(2, cadena.eslabones);
        }

        [Test]
        public void La_cadena_y_la_marca_siguen_entre_jugadas_del_mismo_turno()
        {
            var cadena = new EstadoCadena();
            var cat = CatalogoElementos.Nucleo();
            var b = Golem();
            MotorDano.Calcular(new List<CartaDano> { Hechizo("hielo", 8) }, b, null, cadena, null, cat);
            var r = MotorDano.Calcular(new List<CartaDano> { Hechizo("fuego", 10) }, b, null, cadena, null, cat);
            // igual que el caso B: Fuego → Explosivo con C = 1.1 → 12
            Assert.AreEqual(12, r.golpes[0].valor);
            Assert.AreEqual(CatalogoElementos.Explosivo, r.golpes[0].compuesto);
            CollectionAssertContains(r.efectos, CatalogoElementos.Explosivo);
        }

        [Test]
        public void Un_golpe_absorbido_no_aplica_efectos()
        {
            var b = Golem();
            b.absorbe.Add("luz");
            var r = MotorDano.Calcular(new List<CartaDano> { Hechizo("rayo", 6), Hechizo("luz", 8) }, b, null, null, null, CatalogoElementos.Nucleo());
            Assert.IsTrue(r.golpes[1].cura);
            Assert.AreEqual(0, r.efectos.Count);
        }

        [Test]
        public void Pareja_sin_compuesto_activo_no_reacciona()
        {
            // Hielo + Luz sería Prisma, que no está activo en la entrega
            var r = MotorDano.Calcular(new List<CartaDano> { Hechizo("hielo", 8), Hechizo("luz", 8) }, Golem(), null, null, null, CatalogoElementos.Nucleo());
            Assert.IsFalse(r.golpes[1].reacciona);
            Assert.AreEqual(null, r.golpes[1].compuesto);
        }

        static void CollectionAssertContains(List<string> lista, string x) => Assert.IsTrue(lista.Contains(x), x);
    }
}

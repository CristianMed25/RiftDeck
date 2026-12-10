// Generado desde elementos_de_comprension/datos/formula.json (los 38 ejemplos de §4.10).
using System.Collections.Generic;
using NUnit.Framework;
using RiftDeck.Combate.Motor;

namespace RiftDeck.Tests
{
    public class MotorDanoFormulaTests
    {
        static ParametrosDano Base() => new ParametrosDano();

        static void Comprobar(BichoDano b, JugadorDano j, List<CartaDano> cartas, ParametrosDano p, int[] golpes, int total)
        {
            var r = MotorDano.Calcular(cartas, b, j, new EstadoCadena(), p, CatalogoElementos.Nucleo());
            var obtenidos = r.golpes.ConvertAll(g => g.valor).ToArray();
            Assert.AreEqual(golpes, obtenidos, r.Texto);
            Assert.AreEqual(total, r.Total, r.Texto);
        }

        [Test] public void golem_a()
        {
            var b = new BichoDano { nombre = "Gólem de magma", vidaMax = 180, vida = 180, jefe = false, res = new Dictionary<string,double>{{"fuego",100},{"cortante",50},{"hielo",-50},{"perforante",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Fuego", valorBase = 10, fisico = "", elementos = new List<string>{"fuego"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Hielo", valorBase = 8, fisico = "", elementos = new List<string>{"hielo"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Rayo", valorBase = 6, fisico = "", elementos = new List<string>{"rayo"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 0, 10, 14 }, 24);
        }

        [Test] public void golem_a_c3()
        {
            var b = new BichoDano { nombre = "Gólem de magma", vidaMax = 180, vida = 180, jefe = false, res = new Dictionary<string,double>{{"fuego",100},{"cortante",50},{"hielo",-50},{"perforante",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            p.c3 = false;
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Fuego", valorBase = 10, fisico = "", elementos = new List<string>{"fuego"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Hielo", valorBase = 8, fisico = "", elementos = new List<string>{"hielo"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Rayo", valorBase = 6, fisico = "", elementos = new List<string>{"rayo"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 0, 13, 14 }, 27);
        }

        [Test] public void golem_b()
        {
            var b = new BichoDano { nombre = "Gólem de magma", vidaMax = 180, vida = 180, jefe = false, res = new Dictionary<string,double>{{"fuego",100},{"cortante",50},{"hielo",-50},{"perforante",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Hielo", valorBase = 8, fisico = "", elementos = new List<string>{"hielo"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Fuego", valorBase = 10, fisico = "", elementos = new List<string>{"fuego"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Rayo", valorBase = 6, fisico = "", elementos = new List<string>{"rayo"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 12, 12, 5 }, 29);
        }

        [Test] public void golem_c()
        {
            var b = new BichoDano { nombre = "Gólem de magma", vidaMax = 180, vida = 180, jefe = false, res = new Dictionary<string,double>{{"fuego",100},{"cortante",50},{"hielo",-50},{"perforante",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Hielo", valorBase = 8, fisico = "", elementos = new List<string>{"hielo"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Rayo", valorBase = 6, fisico = "", elementos = new List<string>{"rayo"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Fuego", valorBase = 10, fisico = "", elementos = new List<string>{"fuego"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 12, 12, 9 }, 33);
        }

        [Test] public void golem_d()
        {
            var b = new BichoDano { nombre = "Gólem de magma", vidaMax = 180, vida = 180, jefe = false, res = new Dictionary<string,double>{{"fuego",100},{"cortante",50},{"hielo",-50},{"perforante",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Fuego", valorBase = 10, fisico = "", elementos = new List<string>{"fuego"}, enlazar = true, critico = false },
                new CartaDano { nombre = "Hielo", valorBase = 8, fisico = "", elementos = new List<string>{"hielo"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Rayo", valorBase = 6, fisico = "", elementos = new List<string>{"rayo"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 14, 7 }, 21);
        }

        [Test] public void golem_e()
        {
            var b = new BichoDano { nombre = "Gólem de magma", vidaMax = 180, vida = 180, jefe = false, res = new Dictionary<string,double>{{"fuego",100},{"cortante",50},{"hielo",-50},{"perforante",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Fuego", valorBase = 10, fisico = "", elementos = new List<string>{"fuego"}, enlazar = true, critico = false },
                new CartaDano { nombre = "Hielo", valorBase = 8, fisico = "", elementos = new List<string>{"hielo"}, enlazar = true, critico = false },
                new CartaDano { nombre = "Rayo", valorBase = 6, fisico = "", elementos = new List<string>{"rayo"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 21 }, 21);
        }

        [Test] public void espectro_espada()
        {
            var b = new BichoDano { nombre = "Espectro", vidaMax = 250, vida = 250, jefe = false, res = new Dictionary<string,double>{{"oscuridad",100},{"toxina",50},{"cortante",25},{"hielo",-50},{"luz",-50},{"impacto",-25}}, absorbe = new List<string>{"fuego"}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Espada ígnea", valorBase = 12, fisico = "cortante", elementos = new List<string>{"fuego"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { -9 }, -9);
        }

        [Test] public void espectro_luz_rayo()
        {
            var b = new BichoDano { nombre = "Espectro", vidaMax = 250, vida = 250, jefe = false, res = new Dictionary<string,double>{{"oscuridad",100},{"toxina",50},{"cortante",25},{"hielo",-50},{"luz",-50},{"impacto",-25}}, absorbe = new List<string>{"fuego"}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Luz", valorBase = 8, fisico = "", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Rayo", valorBase = 10, fisico = "", elementos = new List<string>{"rayo"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 12, 21 }, 33);
        }

        [Test] public void espectro_osc()
        {
            var b = new BichoDano { nombre = "Espectro", vidaMax = 250, vida = 250, jefe = false, res = new Dictionary<string,double>{{"oscuridad",100},{"toxina",50},{"cortante",25},{"hielo",-50},{"luz",-50},{"impacto",-25}}, absorbe = new List<string>{"fuego"}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Oscuridad", valorBase = 10, fisico = "", elementos = new List<string>{"oscuridad"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 0 }, 0);
        }

        [Test] public void espectro_luz_osc()
        {
            var b = new BichoDano { nombre = "Espectro", vidaMax = 250, vida = 250, jefe = false, res = new Dictionary<string,double>{{"oscuridad",100},{"toxina",50},{"cortante",25},{"hielo",-50},{"luz",-50},{"impacto",-25}}, absorbe = new List<string>{"fuego"}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Luz", valorBase = 8, fisico = "", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Oscuridad", valorBase = 10, fisico = "", elementos = new List<string>{"oscuridad"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 12, 17 }, 29);
        }

        [Test] public void espectro_radiante()
        {
            var b = new BichoDano { nombre = "Espectro", vidaMax = 250, vida = 250, jefe = false, res = new Dictionary<string,double>{{"oscuridad",100},{"toxina",50},{"cortante",25},{"hielo",-50},{"luz",-50},{"impacto",-25}}, absorbe = new List<string>{"fuego"}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Fuego", valorBase = 10, fisico = "", elementos = new List<string>{"fuego"}, enlazar = true, critico = false },
                new CartaDano { nombre = "Luz", valorBase = 8, fisico = "", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { -23 }, -23);
        }

        [Test] public void espectro_cebo()
        {
            var b = new BichoDano { nombre = "Espectro con Cebo de Hielo", vidaMax = 250, vida = 250, jefe = false, res = new Dictionary<string,double>{{"oscuridad",100},{"toxina",50},{"cortante",25},{"hielo",-50},{"luz",-50},{"impacto",-25}}, absorbe = new List<string>{"fuego","hielo"}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Hielo", valorBase = 10, fisico = "", elementos = new List<string>{"hielo"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { -15 }, -15);
        }

        [Test] public void caballero_1()
        {
            var b = new BichoDano { nombre = "Caballero (2.ª vida)", vidaMax = 400, vida = 400, jefe = true, res = new Dictionary<string,double>{{"cortante",50},{"hielo",25},{"rayo",-25},{"impacto",-50},{"oscuridad",-50}}, absorbe = new List<string>{"luz"}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = true, barrera = 0, defensaMayor = true, vulnerable = true, viral = 2, corrosion = 2, enfermedad = 0 };
            var p = Base();
            p.c4Antes = true;
            p.dSumado = true;
            p.topeJefeActivo = false;
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{{"impacto",100}}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Hielo", valorBase = 8, fisico = "", elementos = new List<string>{"hielo"}, enlazar = true, critico = false },
                new CartaDano { nombre = "Rayo", valorBase = 6, fisico = "", elementos = new List<string>{"rayo"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Martillo", valorBase = 20, fisico = "impacto", elementos = new List<string>{}, enlazar = false, critico = true },
            };
            Comprobar(b, j, cartas, p, new[] { 32, 396 }, 428);
        }

        [Test] public void caballero_2()
        {
            var b = new BichoDano { nombre = "Caballero (2.ª vida)", vidaMax = 400, vida = 400, jefe = true, res = new Dictionary<string,double>{{"cortante",50},{"hielo",25},{"rayo",-25},{"impacto",-50},{"oscuridad",-50}}, absorbe = new List<string>{"luz"}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = true, barrera = 0, defensaMayor = true, vulnerable = true, viral = 2, corrosion = 2, enfermedad = 0 };
            var p = Base();
            p.c4Antes = true;
            p.dSumado = true;
            p.topeJefeActivo = true;
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{{"impacto",100}}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Hielo", valorBase = 8, fisico = "", elementos = new List<string>{"hielo"}, enlazar = true, critico = false },
                new CartaDano { nombre = "Rayo", valorBase = 6, fisico = "", elementos = new List<string>{"rayo"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Martillo", valorBase = 20, fisico = "impacto", elementos = new List<string>{}, enlazar = false, critico = true },
            };
            Comprobar(b, j, cartas, p, new[] { 32, 160 }, 192);
        }

        [Test] public void caballero_3()
        {
            var b = new BichoDano { nombre = "Caballero (2.ª vida)", vidaMax = 400, vida = 400, jefe = true, res = new Dictionary<string,double>{{"cortante",50},{"hielo",25},{"rayo",-25},{"impacto",-50},{"oscuridad",-50}}, absorbe = new List<string>{"luz"}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = true, barrera = 0, defensaMayor = true, vulnerable = true, viral = 2, corrosion = 2, enfermedad = 0 };
            var p = Base();
            p.c4Antes = true;
            p.dSumado = false;
            p.topeJefeActivo = false;
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{{"impacto",100}}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Hielo", valorBase = 8, fisico = "", elementos = new List<string>{"hielo"}, enlazar = true, critico = false },
                new CartaDano { nombre = "Rayo", valorBase = 6, fisico = "", elementos = new List<string>{"rayo"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Martillo", valorBase = 20, fisico = "impacto", elementos = new List<string>{}, enlazar = false, critico = true },
            };
            Comprobar(b, j, cartas, p, new[] { 35, 440 }, 475);
        }

        [Test] public void caballero_4()
        {
            var b = new BichoDano { nombre = "Caballero (2.ª vida)", vidaMax = 400, vida = 400, jefe = true, res = new Dictionary<string,double>{{"cortante",50},{"hielo",25},{"rayo",-25},{"impacto",-50},{"oscuridad",-50}}, absorbe = new List<string>{"luz"}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = true, barrera = 0, defensaMayor = true, vulnerable = true, viral = 2, corrosion = 2, enfermedad = 0 };
            var p = Base();
            p.c4Antes = false;
            p.dSumado = true;
            p.topeJefeActivo = false;
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{{"impacto",100}}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Hielo", valorBase = 8, fisico = "", elementos = new List<string>{"hielo"}, enlazar = true, critico = false },
                new CartaDano { nombre = "Rayo", valorBase = 6, fisico = "", elementos = new List<string>{"rayo"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Martillo", valorBase = 20, fisico = "impacto", elementos = new List<string>{}, enlazar = false, critico = true },
            };
            Comprobar(b, j, cartas, p, new[] { 0, 308 }, 308);
        }

        [Test] public void caballero_5()
        {
            var b = new BichoDano { nombre = "Caballero (2.ª vida)", vidaMax = 400, vida = 400, jefe = true, res = new Dictionary<string,double>{{"cortante",50},{"hielo",25},{"rayo",-25},{"impacto",-50},{"oscuridad",-50}}, absorbe = new List<string>{"luz"}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = true, barrera = 0, defensaMayor = true, vulnerable = true, viral = 2, corrosion = 2, enfermedad = 0 };
            var p = Base();
            p.c4Antes = false;
            p.dSumado = false;
            p.topeJefeActivo = false;
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{{"impacto",100}}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Hielo", valorBase = 8, fisico = "", elementos = new List<string>{"hielo"}, enlazar = true, critico = false },
                new CartaDano { nombre = "Rayo", valorBase = 6, fisico = "", elementos = new List<string>{"rayo"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Martillo", valorBase = 20, fisico = "impacto", elementos = new List<string>{}, enlazar = false, critico = true },
            };
            Comprobar(b, j, cartas, p, new[] { 0, 220 }, 220);
        }

        [Test] public void caballero_6()
        {
            var b = new BichoDano { nombre = "Caballero (2.ª vida)", vidaMax = 400, vida = 400, jefe = true, res = new Dictionary<string,double>{{"cortante",50},{"hielo",25},{"rayo",-25},{"impacto",-50},{"oscuridad",-50}}, absorbe = new List<string>{"luz"}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = true, barrera = 0, defensaMayor = true, vulnerable = true, viral = 2, corrosion = 2, enfermedad = 0 };
            var p = Base();
            p.c4Antes = false;
            p.dSumado = true;
            p.topeJefeActivo = true;
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{{"impacto",100}}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Hielo", valorBase = 8, fisico = "", elementos = new List<string>{"hielo"}, enlazar = true, critico = false },
                new CartaDano { nombre = "Rayo", valorBase = 6, fisico = "", elementos = new List<string>{"rayo"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Martillo", valorBase = 20, fisico = "impacto", elementos = new List<string>{}, enlazar = false, critico = true },
            };
            Comprobar(b, j, cartas, p, new[] { 0, 160 }, 160);
        }

        [Test] public void angel_1()
        {
            var b = new BichoDano { nombre = "Ángel", vidaMax = 200, vida = 200, jefe = false, res = new Dictionary<string,double>{{"luz",50},{"oscuridad",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Lanza sagrada", valorBase = 20, fisico = "perforante", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 10 }, 10);
        }

        [Test] public void angel_2()
        {
            var b = new BichoDano { nombre = "Ángel", vidaMax = 200, vida = 200, jefe = false, res = new Dictionary<string,double>{{"luz",50},{"oscuridad",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "oscuridad" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Lanza", valorBase = 20, fisico = "perforante", elementos = new List<string>{}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 30 }, 30);
        }

        [Test] public void angel_3()
        {
            var b = new BichoDano { nombre = "Ángel", vidaMax = 200, vida = 200, jefe = false, res = new Dictionary<string,double>{{"luz",50},{"oscuridad",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "oscuridad" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Lanza sagrada", valorBase = 20, fisico = "perforante", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 20 }, 20);
        }

        [Test] public void angel_3_combinar()
        {
            var b = new BichoDano { nombre = "Ángel", vidaMax = 200, vida = 200, jefe = false, res = new Dictionary<string,double>{{"luz",50},{"oscuridad",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            p.c12Promedio = false;
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "oscuridad" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Lanza sagrada", valorBase = 20, fisico = "perforante", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 20 }, 20);
        }

        [Test] public void angel_4()
        {
            var b = new BichoDano { nombre = "Ángel", vidaMax = 200, vida = 200, jefe = false, res = new Dictionary<string,double>{{"luz",50},{"oscuridad",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{{"oscuridad",50}}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "oscuridad" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Lanza sagrada", valorBase = 20, fisico = "perforante", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 25 }, 25);
        }

        [Test] public void angel_5()
        {
            var b = new BichoDano { nombre = "Ángel", vidaMax = 200, vida = 200, jefe = false, res = new Dictionary<string,double>{{"luz",50},{"oscuridad",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{{"oscuridad",50},{"luz",50}}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "oscuridad" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Lanza sagrada", valorBase = 20, fisico = "perforante", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 30 }, 30);
        }

        [Test] public void angel_6()
        {
            var b = new BichoDano { nombre = "Ángel", vidaMax = 200, vida = 200, jefe = false, res = new Dictionary<string,double>{{"luz",50},{"oscuridad",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            p.c10Promedio = true;
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{{"oscuridad",100}}, campos = 0, imbuir = "oscuridad" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Lanza sagrada", valorBase = 20, fisico = "perforante", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 30 }, 30);
        }

        [Test] public void angel_6_mayor()
        {
            var b = new BichoDano { nombre = "Ángel", vidaMax = 200, vida = 200, jefe = false, res = new Dictionary<string,double>{{"luz",50},{"oscuridad",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            p.c10Promedio = false;
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{{"oscuridad",100}}, campos = 0, imbuir = "oscuridad" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Lanza sagrada", valorBase = 20, fisico = "perforante", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 40 }, 40);
        }

        [Test] public void angel_7()
        {
            var b = new BichoDano { nombre = "Ángel", vidaMax = 200, vida = 200, jefe = false, res = new Dictionary<string,double>{{"luz",50},{"oscuridad",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "oscuridad" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Rayo de luz", valorBase = 20, fisico = "", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 10 }, 10);
        }

        [Test] public void angel_8()
        {
            var b = new BichoDano { nombre = "Ángel que absorbe Luz", vidaMax = 200, vida = 200, jefe = false, res = new Dictionary<string,double>{{"oscuridad",-50}}, absorbe = new List<string>{"luz"}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "oscuridad" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Lanza sagrada", valorBase = 20, fisico = "perforante", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { -25 }, -25);
        }

        [Test] public void angel_8_combinar()
        {
            var b = new BichoDano { nombre = "Ángel que absorbe Luz", vidaMax = 200, vida = 200, jefe = false, res = new Dictionary<string,double>{{"oscuridad",-50}}, absorbe = new List<string>{"luz"}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            p.c12Promedio = false;
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "oscuridad" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Lanza sagrada", valorBase = 20, fisico = "perforante", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 20 }, 20);
        }

        [Test] public void angel_9()
        {
            var b = new BichoDano { nombre = "Ángel que absorbe Luz", vidaMax = 200, vida = 200, jefe = false, res = new Dictionary<string,double>{{"oscuridad",-50}}, absorbe = new List<string>{"luz"}, espiritu = 0, imperil = new Dictionary<string,double>{{"oscuridad",50}}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "oscuridad" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Lanza sagrada", valorBase = 20, fisico = "perforante", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { -30 }, -30);
        }

        [Test] public void angel_10()
        {
            var b = new BichoDano { nombre = "Ángel inmune a Luz", vidaMax = 200, vida = 200, jefe = false, res = new Dictionary<string,double>{{"luz",100},{"oscuridad",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "oscuridad" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Lanza sagrada", valorBase = 20, fisico = "perforante", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 15 }, 15);
        }

        [Test] public void angel_11()
        {
            var b = new BichoDano { nombre = "Ángel con Luz +200 %", vidaMax = 200, vida = 200, jefe = false, res = new Dictionary<string,double>{{"luz",200},{"oscuridad",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "oscuridad" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Lanza sagrada", valorBase = 20, fisico = "perforante", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 5 }, 5);
        }

        [Test] public void angel_osc_luz()
        {
            var b = new BichoDano { nombre = "Ángel", vidaMax = 200, vida = 200, jefe = false, res = new Dictionary<string,double>{{"luz",50},{"oscuridad",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Oscuridad", valorBase = 20, fisico = "", elementos = new List<string>{"oscuridad"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Luz", valorBase = 20, fisico = "", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 30, 33 }, 63);
        }

        [Test] public void angel_luz_osc()
        {
            var b = new BichoDano { nombre = "Ángel", vidaMax = 200, vida = 200, jefe = false, res = new Dictionary<string,double>{{"luz",50},{"oscuridad",-50}}, absorbe = new List<string>{}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Luz", valorBase = 20, fisico = "", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Oscuridad", valorBase = 20, fisico = "", elementos = new List<string>{"oscuridad"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 10, 33 }, 43);
        }

        [Test] public void angel_abs_luz_primero()
        {
            var b = new BichoDano { nombre = "Ángel que absorbe Luz", vidaMax = 200, vida = 200, jefe = false, res = new Dictionary<string,double>{{"oscuridad",-50}}, absorbe = new List<string>{"luz"}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Luz", valorBase = 20, fisico = "", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Oscuridad", valorBase = 20, fisico = "", elementos = new List<string>{"oscuridad"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { -20, 30 }, 10);
        }

        [Test] public void angel_abs_osc_luz()
        {
            var b = new BichoDano { nombre = "Ángel que absorbe Luz", vidaMax = 200, vida = 200, jefe = false, res = new Dictionary<string,double>{{"oscuridad",-50}}, absorbe = new List<string>{"luz"}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            var j = new JugadorDano { amplificar = new Dictionary<string,double>{}, campos = 0, imbuir = "" };
            var cartas = new List<CartaDano> {
                new CartaDano { nombre = "Oscuridad", valorBase = 20, fisico = "", elementos = new List<string>{"oscuridad"}, enlazar = false, critico = false },
                new CartaDano { nombre = "Luz", valorBase = 20, fisico = "", elementos = new List<string>{"luz"}, enlazar = false, critico = false },
            };
            Comprobar(b, j, cartas, p, new[] { 30, 33 }, 63);
        }

        [Test] public void dot_espectro()
        {
            var b = new BichoDano { nombre = "Espectro", vidaMax = 250, vida = 250, jefe = false, res = new Dictionary<string,double>{{"oscuridad",100},{"toxina",50},{"cortante",25},{"hielo",-50},{"luz",-50},{"impacto",-25}}, absorbe = new List<string>{"fuego"}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = false, barrera = 0, defensaMayor = false, vulnerable = false, viral = 0, corrosion = 0, enfermedad = 0 };
            var p = Base();
            Assert.AreEqual(13, MotorDano.DanoPorTurno(b, 5, p));
        }

        [Test] public void dot_caballero()
        {
            var b = new BichoDano { nombre = "Caballero (2.ª vida)", vidaMax = 400, vida = 400, jefe = true, res = new Dictionary<string,double>{{"cortante",50},{"hielo",25},{"rayo",-25},{"impacto",-50},{"oscuridad",-50}}, absorbe = new List<string>{"luz"}, espiritu = 0, imperil = new Dictionary<string,double>{}, escudo = true, barrera = 0, defensaMayor = true, vulnerable = true, viral = 2, corrosion = 2, enfermedad = 0 };
            var p = Base();
            Assert.AreEqual(35, MotorDano.DanoPorTurno(b, 5, p));
        }

    }
}

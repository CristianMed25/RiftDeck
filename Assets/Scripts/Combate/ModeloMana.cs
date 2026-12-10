using System;

namespace RiftDeck.Combate
{
    /// <summary>
    /// Maná estilo Legends of Runeterra (§1.4): en el turno N contra el enemigo actual hay N de
    /// maná, con tope 10. Lo que sobra pasa a la reserva (hasta 3), que paga cualquier carta y
    /// los sabotajes. Se gasta primero el maná del turno y después la reserva.
    /// </summary>
    public sealed class ModeloMana
    {
        public const int Tope = 10;
        public const int MaxReserva = 3;

        public int Turno { get; private set; }
        public int Maximo { get; private set; }
        public int Mana { get; private set; }
        public int Reserva { get; private set; }
        /// <summary>Pánico (sabotaje): el próximo turno empieza con este maná de menos.</summary>
        public int Penalizacion { get; set; }
        /// <summary>Cuánto sube el máximo por turno (Maná rápido = 2).</summary>
        public int Paso { get; set; } = 1;

        public int Disponible => Mana + Reserva;

        public void EmpezarTurno(int turno)
        {
            Turno = turno;
            Maximo = Math.Min(Tope, Math.Max(1, turno * Paso));
            Mana = Math.Max(0, Maximo - Penalizacion);
            Penalizacion = 0;
        }

        public bool Alcanza(int costo) => costo <= Disponible;

        /// <summary>Paga el costo; devuelve cuánto salió de la reserva (para el Impuesto).</summary>
        public int Pagar(int costo)
        {
            if (costo < 0) throw new ArgumentOutOfRangeException(nameof(costo));
            if (!Alcanza(costo)) throw new InvalidOperationException("No alcanza el maná.");
            int deMana = Math.Min(costo, Mana);
            Mana -= deMana;
            int deReserva = costo - deMana;
            Reserva -= deReserva;
            return deReserva;
        }

        /// <summary>Paga solo con la reserva (los sabotajes).</summary>
        public bool PagarConReserva(int costo)
        {
            if (costo > Reserva) return false;
            Reserva -= costo;
            return true;
        }

        /// <summary>Quita reserva (Impuesto); nunca baja de 0.</summary>
        public void QuitarReserva(int n) => Reserva = Math.Max(0, Reserva - n);

        public void SumarReserva(int n) => Reserva = Math.Min(MaxReserva, Reserva + n);

        /// <summary>Al pasar: lo que sobra va a la reserva.</summary>
        public void TerminarTurno()
        {
            Reserva = Math.Min(MaxReserva, Reserva + Mana);
            Mana = 0;
        }

        /// <summary>Enemigo nuevo: el conteo de turnos vuelve a empezar (la reserva se conserva).</summary>
        public void NuevoEnemigo() { Turno = 0; Maximo = 0; Mana = 0; }
    }
}

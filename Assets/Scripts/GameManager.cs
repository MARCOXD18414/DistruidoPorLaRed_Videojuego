// =====================================================================================
//  ECONOMÍA CIRCULAR EN LA PUNTILLA  —  GameManager.cs
//  Toda la simulación en un solo lugar, con reglas simples y visibles:
//    1. MUELLE   : salir a pescar, peces pequeños, mejorar lancha, sobrepesca, limpiar playa.
//    2. PROCESO  : desviscerar -> mojarra limpia + vísceras, desvisceradores, máquina (3 niveles).
//    3. PATIO    : vender mojarra, tirar vísceras (calle / canal), composta, limpiar calles.
//  Al terminar cada día sale UNA tarjeta de evento.
//  La UI no se toca desde aquí: este script expone estado, métodos de acción (que
//  devuelven un texto corto con el resultado) y eventos C# que escucha UIController.
//  Todos los números de balance son públicos para ajustarlos en el Inspector.
//  Regla de compras: para comprar o mejorar necesitas MÁS dinero que el costo
//  (si tienes igual o menos, no te deja).
// =====================================================================================
using System;
using UnityEngine;
using Random = UnityEngine.Random;

public enum CausaFin { Ninguna, Quiebra, Comunidad, Agua, SinMaquina, Victoria }

/// <summary>Resultado de una acción: texto corto para mostrar flotando y si fue bueno o malo.</summary>
public struct Resultado
{
    public string texto; public bool bueno;
    public Resultado(string t, bool b) { texto = t; bueno = b; }
    public static Resultado Nada => new Resultado(null, true);
}

/// <summary>Tarjeta que pausa el juego: evento del día o decisión rápida.</summary>
public class Tarjeta
{
    public string titulo, texto, imagen;          // imagen = archivo en StreamingAssets/Juego
    public string botonA, botonB;                 // botonB = null -> solo un botón
    public Action accionA, accionB;
}

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    // ------------------------------------------------------------------ EVENTOS PARA LA UI
    public event Action OnJuegoIniciado;
    public event Action<Tarjeta> OnTarjeta;             // mostrar tarjeta (la UI pausa)
    public event Action<string, bool> OnAviso;          // mensaje en el centro (texto, bueno)
    public event Action<string, string> OnBanner;       // aviso GRANDE: "DÍA 2" / "¡A PESCAR!"
    public event Action<string, bool> OnFlotanteMuelle; // "+25 kg" al regresar la lancha
    public event Action<string, bool> OnFlotanteProceso;// "+17 kg limpia" al terminar de desviscerar
    public event Action OnMaquinaComprada;
    public event Action<CausaFin> OnFin;

    // ------------------------------------------------------------------ BALANCE (Inspector)
    [Header("Tiempo")]
    [Tooltip("Segundos que dura cada día.")]
    public float duracionDia = 90f;
    public int diasParaGanar = 5;

    [Header("Inicio")]
    public float dineroInicial = 1200f;
    public float comunidadInicial = 100f;
    public float aguaInicial = 100f;

    [Header("1. Muelle - Pesca")]
    [Tooltip("Segundos que tarda un viaje (enfriamiento del botón).")]
    public float duracionViaje = 3f;
    [Tooltip("Gasolina por viaje (se muestra en el botón).")]
    public float costoViaje = 200f;
    [Range(0, 100)] public float probNormal = 60f;
    [Range(0, 100)] public float probAbundante = 30f;
    [Range(0, 100)] public float probPequenos = 10f;
    public float kgNormal = 20f;
    public float kgAbundante = 40f;
    public float kgPequenos = 15f;
    public float aguaDevolverPequenos = 5f;
    public float aguaQuedarsePequenos = 10f;
    [Tooltip("Cada vez que la pesca del día pasa otro múltiplo de este número: aviso y -5% agua.")]
    public float limiteSobrepesca = 100f;
    public float castigoSobrepesca = 5f;
    [Tooltip("Agotamiento: al llegar al límite del día, la prob. de pesca abundante baja a 0 y los kilos a este mínimo (0.4 = 40%).")]
    [Range(0f, 1f)] public float kgMinimoAgotado = 0.4f;
    [Tooltip("Contaminación extra del agua por viaje cuando ya pescaste el límite del día.")]
    public float aguaExtraPorAgotamiento = 3f;

    [Header("1. Muelle - Agua sucia = menos pescado")]
    [Tooltip("Debajo de este % de agua sale una alerta y pescas menos.")]
    public float umbralAguaBaja = 50f;
    [Range(0f, 1f)] public float kgConAguaBaja = 0.7f;
    [Tooltip("Debajo de este % de agua el pescado baja muchísimo.")]
    public float umbralAguaCritica = 15f;
    [Range(0f, 1f)] public float kgConAguaCritica = 0.3f;

    [Header("1. Muelle - Mejorar lancha")]
    public float costoMejoraLancha = 500f;
    public int nivelMaxLancha = 3;
    [Tooltip("Multiplicador de kilos por nivel (nivel 1, 2, 3).")]
    public float[] kgPorNivel = { 1f, 1.5f, 2f };
    [Tooltip("% de Calidad del Agua que contamina la lancha en cada viaje, por nivel (nivel 1, 2, 3).")]
    public float[] aguaPorViaje = { 2f, 1.5f, 0.5f };

    [Header("1. Muelle - Limpiar playa")]
    public float costoLimpiarPlaya = 250f;
    public float aguaLimpiarPlaya = 10f;
    [Tooltip("Segundos de espera después de usarla (además, solo 1 vez por día).")]
    public float esperaLimpiarPlaya = 40f;

    [Header("Inactividad")]
    [Tooltip("Si pasan estos segundos sin que hagas nada, la cooperativa se queda parada.")]
    public float tiempoInactividad = 30f;
    public float castigoInactividadComunidad = 5f;
    public float castigoInactividadDinero = 50f;
    [Tooltip("El día 1 no se cobra dinero por inactividad (día para aprender).")]
    public bool perdonarDineroDia1 = true;

    [Header("2. Proceso - Desviscerado")]
    public float duracionDesviscerado = 2f;
    [Range(0f, 1f)] [Tooltip("0.7 = 70% mojarra limpia y 30% vísceras.")]
    public float rendimientoLimpio = 0.7f;
    [Tooltip("Costo de cada desviscerador (1º, 2º, 3º).")]
    public float[] costoAyudantes = { 500f, 750f, 1000f };
    [Tooltip("Cada desviscerador baja el % de vísceras en esto (0.015 = 1.5%).")]
    public float reduccionViscerasPorAyudante = 0.015f;
    [Tooltip("Tope de reducción total de vísceras (0.045 = 4.5%).")]
    public float reduccionViscerasMax = 0.045f;
    [Tooltip("Con desvisceradores el proceso es automático y más rápido.")]
    public float aceleracionPorAyudante = 0.35f;

    [Header("2. Proceso - Máquina de composta")]
    public float costoMaquina = 1000f;
    [Tooltip("Costo para subir la máquina a nivel 2 y a nivel 3.")]
    public float[] costoMejoraMaquina = { 1500f, 2000f };
    [Tooltip("Segundos de espera entre tandas, por nivel (1, 2, 3).")]
    public float[] esperaMaquinaPorNivel = { 45f, 30f, 15f };
    [Tooltip("Kilos de vísceras que la máquina composta por tanda.")]
    public float capacidadMaquina = 50f;

    [Header("3. Patio y ventas")]
    public float precioMojarra = 28f;
    public float precioComposta = 18f;
    /// <summary>Tope de kilos de composta que se pueden vender por día (edítalo aquí).</summary>
    public const float LIMITE_DIARIO_COMPOSTA_KG = 20f;
    [Tooltip("Cada vez que vendes esta cantidad de kg de mojarra, la Comunidad sube 'comunidadPorVenta'.")]
    public float kgPorBonoVenta = 10f;
    public float comunidadPorVenta = 0.5f;
    [Tooltip("Tirar vísceras: % que se pierde por cada 'kgPorPuntoTirar' kg (calle = Comunidad, canal = Agua).")]
    public float castigoCalle = 1f;
    public float castigoCanal = 1f;
    public float kgPorPuntoTirar = 3f;
    public float castigoMaxTirar = 25f;
    [Tooltip("Si acumulas más vísceras que esto, sale la alerta roja.")]
    public float limiteVisceras = 50f;
    [Tooltip("Olor: arriba de 'umbralOlor' kg guardados, cada 'intervaloAcumulacion' s pierdes Comunidad.")]
    public float intervaloAcumulacion = 10f;
    public float umbralOlor = 20f;
    public float olorBase = 1f;
    public float kgPorPuntoOlor = 15f;

    [Header("3. Patio - Limpiar calles")]
    public float costoLimpiarCalles = 300f;
    public float comunidadLimpiarCalles = 10f;
    public float esperaLimpiarCalles = 45f;
    [Tooltip("Si terminas el día sin limpiar las calles, la Comunidad baja esto al amanecer.")]
    public float castigoNoLimpiarCalles = 10f;

    [Header("Comunidad")]
    [Tooltip("Debajo de este % sale una alerta para cuidar el ánimo de la comunidad.")]
    public float umbralComunidadBaja = 50f;
    [Tooltip("Debajo de este % aparece la protesta vecinal.")]
    public float umbralProtesta = 30f;
    public float bonoProtesta = 300f;
    [Tooltip("Pagar el bono de la protesta sube la Comunidad esto.")]
    public float comunidadPorBono = 10f;
    public float castigoProtesta = 10f;
    [Tooltip("Cada lote de mojarra desviscerado (a mano o con desvisceradores) baja la Comunidad esto.")]
    public float costoComunidadPorProceso = 4f;
    [Tooltip("Boicot local: con la Comunidad debajo de este %, te pagan menos por la mojarra y la composta.")]
    public float umbralComunidadCritica = 35f;
    [Tooltip("Boicot local: fracción que te descuentan del pago (0.4 = recibes el 60%).")]
    [Range(0f, 1f)] public float penalizacionVentaBoicot = 0.40f;

    [Header("Eventos del día")]
    public float castigoDerrame = 15f;
    [Range(0f, 1f)] public float multaProfepa = 0.3f;
    public float umbralProfepa = 50f;
    [Tooltip("Pesca invasiva: los viajes tardan este múltiplo (2 = la mitad de rápido).")]
    public float lentitudInvasiva = 2f;
    [Tooltip("Al amanecer, si el agua está por encima de 50%, se regenera esto.")]
    public float regeneracionAgua = 5f;

    [Header("Desgaste acelerado por día")]
    [Tooltip("Multiplicador del desgaste de Agua y Comunidad para los días 1 a 5 (contaminación de la lancha, sobrepesca, olor e inactividad).")]
    public float[] multiplicadorDesgastePorDia = { 1f, 1f, 1.25f, 1.5f, 1.75f };

    [Header("Efecto dominó: agua sucia enoja a la comunidad")]
    [Tooltip("Agua debajo de este % (y arriba de umbralSuciedadAlta): la Comunidad baja x multSuciedadMedia.")]
    public float umbralSuciedadMedia = 50f;
    public float multSuciedadMedia = 2f;
    [Tooltip("Agua debajo de este %: la Comunidad baja x multSuciedadAlta.")]
    public float umbralSuciedadAlta = 25f;
    public float multSuciedadAlta = 3f;

    // ------------------------------------------------------------------ ESTADO (solo lectura)
    public bool JuegoActivo { get; private set; }
    public float Dinero { get; private set; }
    public float Comunidad { get; private set; }
    public float Agua { get; private set; }
    public int Dia { get; private set; }
    public float TiempoDia { get; private set; }            // segundos que faltan
    public float MojarraCruda { get; private set; }
    public float MojarraLimpia { get; private set; }
    public float Visceras { get; private set; }
    public float PescaHoy { get; private set; }
    public int NivelLancha { get; private set; }
    public int Ayudantes { get; private set; }
    public bool TieneMaquina { get; private set; }
    public int NivelMaquina { get; private set; }            // 0 = sin máquina, 1..3
    public int BasuraCalle { get; private set; }
    public bool Pescando { get; private set; }
    public float ProgresoViaje { get; private set; }        // 0..1
    public bool Procesando { get; private set; }
    public float ProgresoProceso { get; private set; }      // 0..1
    public bool PescaInvasivaHoy { get; private set; }
    public CausaFin Causa { get; private set; }
    public float RecargaMaquinaRestante { get; private set; }  // 0 = lista
    public float RecargaPlaya { get; private set; }
    public bool PlayaUsadaHoy { get; private set; }
    public float RecargaCalles { get; private set; }
    public bool LimpioCallesHoy { get; private set; }    // limpiar calles: solo 1 vez por día
    public float TiempoSinHacerNada { get; private set; }

    // ------------------------------------------------------------------ VALORES CALCULADOS (para la UI)
    public bool PuedePescar => JuegoActivo && !Pescando && Alcanza(costoViaje);
    public bool PuedeDesviscerar => JuegoActivo && !Procesando && MojarraCruda > 0.01f;
    public bool AlertaVisceras => Visceras > limiteVisceras;
    public bool MaquinaLista => TieneMaquina && RecargaMaquinaRestante <= 0f;
    public float DuracionViajeActual => duracionViaje * (PescaInvasivaHoy ? lentitudInvasiva : 1f);
    /// <summary>Regla de compras: necesitas MÁS dinero que el costo.</summary>
    public bool Alcanza(float costo) => Dinero > costo;
    /// <summary>0 = peces descansados, 1 = ya pescaste el límite del día.</summary>
    public float Agotamiento => Mathf.Clamp01(PescaHoy / Mathf.Max(1f, limiteSobrepesca));
    public float ProbAbundanteActual => probAbundante * (1f - Agotamiento);
    public float KgPorAgotamiento => Mathf.Lerp(1f, kgMinimoAgotado, Agotamiento);
    /// <summary>Multiplicador de kilos por calidad del agua (1, 0.7 o 0.3).</summary>
    public float KgPorAgua => Agua < umbralAguaCritica ? kgConAguaCritica : Agua < umbralAguaBaja ? kgConAguaBaja : 1f;
    public float AguaPorViajeActual =>
        (aguaPorViaje[Mathf.Clamp(NivelLancha - 1, 0, aguaPorViaje.Length - 1)] + (PescaHoy >= limiteSobrepesca ? aguaExtraPorAgotamiento : 0f)) * DesgasteHoy;
    public float OlorActual => Visceras > umbralOlor ? (olorBase + Mathf.Floor((Visceras - umbralOlor) / Mathf.Max(1f, kgPorPuntoOlor))) * DesgasteComunidadHoy : 0f;
    /// <summary>Desgaste del día actual: 1, 1, 1.25, 1.5, 1.75.</summary>
    public float DesgasteHoy => ObtenerMultiplicadorDesgaste(Dia);
    /// <summary>Efecto dominó: Agua &lt; 25% = x3, Agua &lt; 50% = x2, si no x1.</summary>
    public float MultiplicadorSuciedad => Agua < umbralSuciedadAlta ? multSuciedadAlta : Agua < umbralSuciedadMedia ? multSuciedadMedia : 1f;
    /// <summary>Desgaste de la Comunidad = desgaste del día x suciedad del agua.</summary>
    public float DesgasteComunidadHoy => DesgasteHoy * MultiplicadorSuciedad;
    public float CastigoInactividadActual => castigoInactividadComunidad * DesgasteComunidadHoy;
    public float CastigoSobrepescaActual => castigoSobrepesca * DesgasteHoy;
    /// <summary>Boicot local: Comunidad debajo de umbralComunidadCritica.</summary>
    public bool HayBoicot => Comunidad < umbralComunidadCritica;
    /// <summary>Multiplicador del pago por ventas (1 normal, 0.6 con boicot).</summary>
    public float MultiplicadorVenta => HayBoicot ? 1f - penalizacionVentaBoicot : 1f;
    /// <summary>Kilos de composta que todavía se pueden vender hoy.</summary>
    public float CupoCompostaHoy => Mathf.Max(0f, LIMITE_DIARIO_COMPOSTA_KG - compostaVendidaHoy);
    public float CastigoCalleActual => CastigoTirar(castigoCalle);
    public float CastigoCanalActual => CastigoTirar(castigoCanal);
    float CastigoTirar(float porPunto) => Visceras <= 0.01f ? 0f : Mathf.Min(castigoMaxTirar, Mathf.Ceil(Visceras / Mathf.Max(0.1f, kgPorPuntoTirar)) * porPunto);
    public float TiempoParaInactividad => tiempoInactividad - TiempoSinHacerNada;
    public int MaxAyudantes => costoAyudantes.Length;
    /// <summary>Costo del siguiente desviscerador (0 si ya están todos).</summary>
    public float CostoAyudanteSiguiente => Ayudantes < costoAyudantes.Length ? costoAyudantes[Ayudantes] : 0f;
    /// <summary>% de mojarra limpia actual (0.7 + 1.5% por desviscerador, tope 4.5%).</summary>
    public float RendimientoActual => rendimientoLimpio + Mathf.Min(reduccionViscerasMax, Ayudantes * reduccionViscerasPorAyudante);
    public int NivelMaxMaquina => esperaMaquinaPorNivel.Length;
    public float EsperaMaquinaActual => esperaMaquinaPorNivel[Mathf.Clamp(NivelMaquina - 1, 0, esperaMaquinaPorNivel.Length - 1)];
    /// <summary>Costo de la siguiente mejora de la máquina (0 si ya está al máximo).</summary>
    public float CostoMejoraMaquinaSiguiente => NivelMaquina >= 1 && NivelMaquina - 1 < costoMejoraMaquina.Length ? costoMejoraMaquina[NivelMaquina - 1] : 0f;
    public bool PlayaDisponible => !PlayaUsadaHoy && RecargaPlaya <= 0f;
    /// <summary>¿Queda alguna mejora por comprar? (para el consejo de fin de día)</summary>
    public bool HayMejoraPendiente => NivelLancha < nivelMaxLancha || Ayudantes < MaxAyudantes || !TieneMaquina || NivelMaquina < NivelMaxMaquina;

    float timerAcumulacion, kgVendidosAcum;
    float compostaVendidaHoy;   // kg de composta vendidos hoy (tope: LIMITE_DIARIO_COMPOSTA_KG)

    /// <summary>Multiplicador de desgaste según el día (1 a 5). Fuera de rango usa el primero/último.</summary>
    public float ObtenerMultiplicadorDesgaste(int dia)
    {
        if (multiplicadorDesgastePorDia == null || multiplicadorDesgastePorDia.Length == 0) return 1f;
        return multiplicadorDesgastePorDia[Mathf.Clamp(dia - 1, 0, multiplicadorDesgastePorDia.Length - 1)];
    }
    int tramosSobrepesca, estadoAgua, estadoComunidad;
    bool esperandoTarjeta, mejoroHoy, protestaLanzada, boicotAvisado;

    // =================================================================== CICLO DE VIDA
    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        Reiniciar();
    }

    /// <summary>Empieza una partida nueva.</summary>
    public void IniciarJuego()
    {
        Reiniciar();
        JuegoActivo = true;
        OnJuegoIniciado?.Invoke();
    }

    /// <summary>Detiene la simulación (al volver al menú).</summary>
    public void DetenerJuego() => JuegoActivo = false;

    /// <summary>Lanza el aviso grande del día actual (la UI lo pide al cerrar la historia).</summary>
    public void AnunciarDia() => OnBanner?.Invoke($"DÍA {Dia}", "¡A PESCAR!");

    void Reiniciar()
    {
        JuegoActivo = false; esperandoTarjeta = false;
        Dinero = dineroInicial; Comunidad = comunidadInicial; Agua = aguaInicial;
        Dia = 1; TiempoDia = duracionDia;
        MojarraCruda = MojarraLimpia = Visceras = PescaHoy = 0f;
        NivelLancha = 1; Ayudantes = 0; TieneMaquina = false; NivelMaquina = 0; BasuraCalle = 0;
        Pescando = Procesando = false; ProgresoViaje = ProgresoProceso = 0f;
        PescaInvasivaHoy = false; Causa = CausaFin.Ninguna;
        timerAcumulacion = 0f; tramosSobrepesca = 0; kgVendidosAcum = 0f; compostaVendidaHoy = 0f;
        RecargaMaquinaRestante = RecargaPlaya = RecargaCalles = 0f; PlayaUsadaHoy = false; LimpioCallesHoy = false;
        TiempoSinHacerNada = 0f; mejoroHoy = false;
        estadoAgua = estadoComunidad = 0; protestaLanzada = false; boicotAvisado = false;
    }

    void Update()
    {
        if (!JuegoActivo || esperandoTarjeta) return;
        float dt = Time.deltaTime;
        ActualizarViaje(dt);
        ActualizarProceso(dt);
        ActualizarAcumulacion(dt);
        ActualizarRecargas(dt);
        ActualizarInactividad(dt);
        if (RevisarDerrota()) return;
        RevisarUmbrales();
        if (esperandoTarjeta) return;

        TiempoDia -= dt;
        if (TiempoDia <= 0f) { TiempoDia = 0f; TerminarDia(); }
    }

    // =================================================================== 1. MUELLE
    /// <summary>Botón "SALIR A PESCAR": cobra la gasolina, la lancha contamina un poco y sale.</summary>
    public Resultado SalirAPescar()
    {
        if (!JuegoActivo || Pescando) return Resultado.Nada;
        if (!Alcanza(costoViaje)) return new Resultado("¡Sin dinero para gasolina!", false);
        float humo = AguaPorViajeActual;
        Dinero -= costoViaje;
        CambiarAgua(-humo);
        Pescando = true; ProgresoViaje = 0f;
        Hice();
        return new Resultado($"-${costoViaje:0} gasolina   -{humo:0.#}% Agua", false);
    }

    void ActualizarViaje(float dt)
    {
        if (!Pescando) return;
        ProgresoViaje += dt / Mathf.Max(0.1f, DuracionViajeActual);
        if (ProgresoViaje < 1f) return;
        Pescando = false; ProgresoViaje = 0f;
        LlegaLaLancha();
    }

    /// <summary>Resultado del viaje: menos kilos si ya pescaste mucho hoy o si el agua está sucia.</summary>
    void LlegaLaLancha()
    {
        float mult = kgPorNivel[Mathf.Clamp(NivelLancha - 1, 0, kgPorNivel.Length - 1)] * KgPorAgotamiento * KgPorAgua;
        float pAbund = ProbAbundanteActual;
        float tiro = Random.value * (probNormal + probAbundante + probPequenos);
        string pocos = KgPorAgua < 1f ? "Agua sucia, poca pesca" : Agotamiento > 0.5f ? "Quedan pocos peces" : "Pesca normal";
        if (tiro < probNormal + (probAbundante - pAbund)) AgregarPesca(kgNormal * mult, pocos);
        else if (tiro < probNormal + probAbundante) AgregarPesca(kgAbundante * mult, "¡Pesca abundante!");
        else
        {
            float kg = kgPequenos * mult;
            Mostrar(new Tarjeta
            {
                titulo = "¡PECES PEQUEÑOS EN LA RED!",
                texto = $"Salieron {kg:0} kg de mojarras muy jóvenes.\nSi las dejas crecer, el año que entra habrá más pesca.",
                imagen = "pez_pequeno.png",
                botonA = $"Devolver al agua\n+{aguaDevolverPequenos:0}% Agua",
                accionA = () => { CambiarAgua(aguaDevolverPequenos); OnFlotanteMuelle?.Invoke($"+{aguaDevolverPequenos:0}% Agua", true); },
                botonB = $"Quedárselos\n+{kg:0} kg, -{aguaQuedarsePequenos:0}% Agua",
                accionB = () => { CambiarAgua(-aguaQuedarsePequenos); AgregarPesca(kg, "Peces pequeños"); }
            });
        }
    }

    void AgregarPesca(float kg, string tipo)
    {
        MojarraCruda += kg;
        PescaHoy += kg;
        OnFlotanteMuelle?.Invoke($"{tipo}: +{kg:0} kg", true);
        int tramos = Mathf.FloorToInt(PescaHoy / limiteSobrepesca);
        while (tramosSobrepesca < tramos)
        {
            tramosSobrepesca++;
            float castigo = CastigoSobrepescaActual;
            CambiarAgua(-castigo);
            OnAviso?.Invoke($"¡SOBREPESCA! (-{castigo:0.##}% Agua)", false);
        }
    }

    /// <summary>Botón "Mejorar lancha": más kilos por viaje y menos contaminación.</summary>
    public Resultado MejorarLancha()
    {
        if (!JuegoActivo) return Resultado.Nada;
        if (NivelLancha >= nivelMaxLancha) return new Resultado("La lancha ya está al máximo", false);
        if (!Alcanza(costoMejoraLancha)) return new Resultado($"Necesitas más de ${costoMejoraLancha:N0}", false);
        Dinero -= costoMejoraLancha;
        NivelLancha++; Hice(); mejoroHoy = true;
        return new Resultado($"¡Lancha nivel {NivelLancha}!  -${costoMejoraLancha:N0}", true);
    }

    /// <summary>Botón "Limpiar playa": cuesta dinero, recupera agua. 1 vez por día y con espera.</summary>
    public Resultado LimpiarPlaya()
    {
        if (!JuegoActivo) return Resultado.Nada;
        if (PlayaUsadaHoy) return new Resultado("Ya limpiaste la playa hoy", false);
        if (RecargaPlaya > 0f) return new Resultado($"Espera {RecargaPlaya:0} s", false);
        if (!Alcanza(costoLimpiarPlaya)) return new Resultado($"Necesitas más de ${costoLimpiarPlaya:N0}", false);
        Dinero -= costoLimpiarPlaya;
        CambiarAgua(aguaLimpiarPlaya);
        PlayaUsadaHoy = true; RecargaPlaya = esperaLimpiarPlaya; Hice();
        return new Resultado($"¡Playa limpia! +{aguaLimpiarPlaya:0}% Agua  -${costoLimpiarPlaya:N0}", true);
    }

    // =================================================================== 2. PROCESO
    /// <summary>Botón "DESVISCERAR MOJARRA": procesa todo el lote.</summary>
    public Resultado Desviscerar()
    {
        if (!JuegoActivo || Procesando) return Resultado.Nada;
        if (MojarraCruda <= 0.01f) return new Resultado("No hay mojarra: ve al Muelle", false);
        Procesando = true; ProgresoProceso = 0f; Hice();
        return new Resultado("Desviscerando...", true);
    }

    float DuracionProcesoActual => duracionDesviscerado / (1f + aceleracionPorAyudante * Mathf.Max(0, Ayudantes - 1));

    void ActualizarProceso(float dt)
    {
        // Con desvisceradores el proceso arranca solo
        if (!Procesando && Ayudantes > 0 && MojarraCruda > 0.01f) { Procesando = true; ProgresoProceso = 0f; }
        if (!Procesando) return;
        ProgresoProceso += dt / Mathf.Max(0.1f, DuracionProcesoActual);
        if (ProgresoProceso < 1f) return;
        Procesando = false; ProgresoProceso = 0f;
        float lote = MojarraCruda;
        MojarraCruda = 0f;
        float limpia = lote * RendimientoActual;
        MojarraLimpia += limpia;
        Visceras += lote - limpia;
        CambiarComunidad(-costoComunidadPorProceso);   // procesar molesta a los vecinos (ruido, olor, tráfico)
        OnFlotanteProceso?.Invoke($"+{limpia:0} kg limpia   +{lote - limpia:0} kg vísceras   -{costoComunidadPorProceso:0.#}% Comunidad", true);
    }

    /// <summary>Botón "COMPRAR MÁQUINA DE COMPOSTA" (queda en nivel 1).</summary>
    public Resultado ComprarMaquina()
    {
        if (!JuegoActivo || TieneMaquina) return Resultado.Nada;
        if (!Alcanza(costoMaquina)) return new Resultado($"Necesitas más de ${costoMaquina:N0}", false);
        Dinero -= costoMaquina;
        TieneMaquina = true; NivelMaquina = 1; Hice(); mejoroHoy = true;
        OnMaquinaComprada?.Invoke();
        OnAviso?.Invoke("¡MÁQUINA DE COMPOSTA INSTALADA!", true);
        return new Resultado($"-${costoMaquina:N0}", false);
    }

    /// <summary>Botón "Mejorar máquina": menos espera entre tandas (45 s -> 30 s -> 15 s).</summary>
    public Resultado MejorarMaquina()
    {
        if (!JuegoActivo || !TieneMaquina) return Resultado.Nada;
        if (NivelMaquina >= NivelMaxMaquina) return new Resultado("La máquina ya está al máximo", false);
        float costo = CostoMejoraMaquinaSiguiente;
        if (!Alcanza(costo)) return new Resultado($"Necesitas más de ${costo:N0}", false);
        Dinero -= costo;
        NivelMaquina++; Hice(); mejoroHoy = true;
        RecargaMaquinaRestante = Mathf.Min(RecargaMaquinaRestante, EsperaMaquinaActual);
        return new Resultado($"¡Máquina nivel {NivelMaquina}! Espera {EsperaMaquinaActual:0} s  -${costo:N0}", true);
    }

    /// <summary>Botón "Contratar desviscerador": proceso automático y menos vísceras (-1.5% c/u).</summary>
    public Resultado ContratarAyudante()
    {
        if (!JuegoActivo) return Resultado.Nada;
        if (Ayudantes >= MaxAyudantes) return new Resultado($"Ya tienes {MaxAyudantes} desvisceradores", false);
        float costo = CostoAyudanteSiguiente;
        if (!Alcanza(costo)) return new Resultado($"Necesitas más de ${costo:N0}", false);
        Dinero -= costo;
        Ayudantes++; Hice(); mejoroHoy = true;
        return new Resultado($"¡Desviscerador {Ayudantes}! Vísceras {(1f - RendimientoActual) * 100:0.#}%  -${costo:N0}", true);
    }

    // =================================================================== 3. PATIO Y VENTAS
    /// <summary>Vende toda la mojarra limpia. Cada 10 kg vendidos alegran a la comunidad.</summary>
    public Resultado VenderMojarra()
    {
        if (!JuegoActivo) return Resultado.Nada;
        if (MojarraLimpia <= 0.01f) return new Resultado("No hay mojarra limpia", false);
        float kg = MojarraLimpia;
        bool boicot = HayBoicot;
        float pago = kg * precioMojarra * MultiplicadorVenta;
        MojarraLimpia = 0f; Hice();
        Dinero += pago;
        kgVendidosAcum += kg;
        int bonos = Mathf.FloorToInt(kgVendidosAcum / Mathf.Max(1f, kgPorBonoVenta));
        kgVendidosAcum -= bonos * kgPorBonoVenta;
        float sube = bonos * comunidadPorVenta;
        if (sube > 0f) CambiarComunidad(sube);
        return new Resultado($"+${pago:N0}" + (boicot ? $" (boicot -{penalizacionVentaBoicot * 100:0}%)" : "") + (sube > 0f ? $"   +{sube:0.#}% Comunidad" : ""), true);
    }

    public Resultado TirarCalle()
    {
        if (!JuegoActivo) return Resultado.Nada;
        if (Visceras <= 0.01f) return new Resultado("No hay vísceras", false);
        BasuraCalle++; Hice();
        float c = CastigoCalleActual; Visceras = 0f;
        CambiarComunidad(-c);
        return new Resultado($"-{c:0}% Comunidad", false);
    }

    public Resultado TirarCanal()
    {
        if (!JuegoActivo) return Resultado.Nada;
        if (Visceras <= 0.01f) return new Resultado("No hay vísceras", false);
        float c = CastigoCanalActual; Visceras = 0f;
        CambiarAgua(-c); Hice();
        return new Resultado($"-{c:0}% Agua", false);
    }

    /// <summary>La máquina composta una tanda (máx. capacidad) y luego espera según su nivel.
    /// Tope diario: LIMITE_DIARIO_COMPOSTA_KG; lo que no cabe se queda guardado como vísceras.</summary>
    public Resultado VenderComposta()
    {
        if (!JuegoActivo) return Resultado.Nada;
        if (!TieneMaquina) return new Resultado("Primero compra la máquina (Proceso)", false);
        if (Visceras <= 0.01f) return new Resultado("No hay vísceras", false);
        float cupoRestante = LIMITE_DIARIO_COMPOSTA_KG - compostaVendidaHoy;
        if (cupoRestante <= 0.01f) return new Resultado($"Ya vendiste el tope de hoy ({LIMITE_DIARIO_COMPOSTA_KG:0} kg). Mañana puedes vender más", false);
        if (!MaquinaLista) return new Resultado($"La máquina sigue compostando ({RecargaMaquinaRestante:0} s)", false);
        float kg = Mathf.Min(Visceras, capacidadMaquina, cupoRestante);
        bool boicot = HayBoicot;
        float pago = kg * precioComposta * MultiplicadorVenta;
        Visceras -= kg;
        Dinero += pago;
        compostaVendidaHoy += kg;
        RecargaMaquinaRestante = EsperaMaquinaActual;
        Hice();
        bool topeAlcanzado = LIMITE_DIARIO_COMPOSTA_KG - compostaVendidaHoy <= 0.01f;
        return new Resultado($"¡Composta vendida! +${pago:N0} ({kg:0.#} kg)" + (boicot ? $" (boicot -{penalizacionVentaBoicot * 100:0}%)" : "") + (topeAlcanzado ? "  Tope de hoy alcanzado" : ""), true);
    }

    /// <summary>Botón "Limpiar calles": cuesta dinero, sube la Comunidad y quita la basura. Con espera.</summary>
    public Resultado LimpiarCalles()
    {
        if (!JuegoActivo) return Resultado.Nada;
        if (LimpioCallesHoy) return new Resultado("Ya limpiaste las calles hoy", false);
        if (RecargaCalles > 0f) return new Resultado($"Espera {RecargaCalles:0} s", false);
        if (!Alcanza(costoLimpiarCalles)) return new Resultado($"Necesitas más de ${costoLimpiarCalles:N0}", false);
        Dinero -= costoLimpiarCalles;
        CambiarComunidad(comunidadLimpiarCalles);
        BasuraCalle = 0;
        RecargaCalles = esperaLimpiarCalles; LimpioCallesHoy = true; Hice();
        return new Resultado($"¡Calles limpias! +{comunidadLimpiarCalles:0}% Comunidad  -${costoLimpiarCalles:N0}", true);
    }

    // =================================================================== TIEMPOS DE ESPERA, OLOR E INACTIVIDAD
    void ActualizarRecargas(float dt)
    {
        if (RecargaMaquinaRestante > 0f)
        {
            RecargaMaquinaRestante = Mathf.Max(0f, RecargaMaquinaRestante - dt);
            if (RecargaMaquinaRestante <= 0f) OnAviso?.Invoke("¡Máquina de composta lista otra vez!", true);
        }
        RecargaPlaya = Mathf.Max(0f, RecargaPlaya - dt);
        RecargaCalles = Mathf.Max(0f, RecargaCalles - dt);
    }

    /// <summary>Olor: arriba de 20 kg de vísceras guardadas, la Comunidad baja cada 10 s.</summary>
    void ActualizarAcumulacion(float dt)
    {
        if (OlorActual <= 0f) { timerAcumulacion = 0f; return; }
        timerAcumulacion += dt;
        if (timerAcumulacion < intervaloAcumulacion) return;
        timerAcumulacion = 0f;
        float olor = OlorActual;
        CambiarComunidad(-olor);
        OnAviso?.Invoke($"¡Las vísceras huelen feo! -{olor:0.##}% Comunidad", false);
    }

    /// <summary>No hacer nada también tiene consecuencias: los pescadores se quedan sin trabajo.</summary>
    void ActualizarInactividad(float dt)
    {
        if (Pescando || Procesando) { TiempoSinHacerNada = 0f; return; }
        TiempoSinHacerNada += dt;
        if (TiempoSinHacerNada < tiempoInactividad) return;
        TiempoSinHacerNada = 0f;
        float castigo = CastigoInactividadActual;
        CambiarComunidad(-castigo);
        float multa = (perdonarDineroDia1 && Dia == 1) ? 0f : castigoInactividadDinero;
        Dinero = Mathf.Max(0f, Dinero - multa);
        OnAviso?.Invoke($"¡La cooperativa está parada! -{castigo:0.##}% Comunidad" + (multa > 0 ? $"  -${multa:0}" : ""), false);
    }

    /// <summary>Avisos al cruzar los límites del agua y la comunidad; protesta debajo de 15%.</summary>
    void RevisarUmbrales()
    {
        int ea = Agua < umbralAguaCritica ? 2 : Agua < umbralAguaBaja ? 1 : 0;
        if (ea > estadoAgua)
            OnAviso?.Invoke(ea == 2 ? "¡AGUA CRÍTICA! Casi no hay peces" : $"¡Cuida la salud del agua! Pescas {(1f - kgConAguaBaja) * 100:0}% menos", false);
        estadoAgua = ea;

        int ec = Comunidad < umbralProtesta ? 2 : Comunidad < umbralComunidadBaja ? 1 : 0;
        if (ec > estadoComunidad && ec == 1) OnAviso?.Invoke("¡Cuida el ánimo de la comunidad!", false);
        estadoComunidad = ec;
        // Boicot local: avisa una vez al entrar (el aviso fijo lo muestra la franja de alertas)
        if (HayBoicot && !boicotAvisado) OnAviso?.Invoke($"¡BOICOT LOCAL! Te pagan {penalizacionVentaBoicot * 100:0}% menos", false);
        boicotAvisado = HayBoicot;
        if (Comunidad >= umbralProtesta + 10f) protestaLanzada = false;
        if (ec == 2 && !protestaLanzada) { protestaLanzada = true; Mostrar(TarjetaProtesta("¡PROTESTA VECINAL!", null)); }
    }

    Tarjeta TarjetaProtesta(string titulo, Action despues)
    {
        return new Tarjeta
        {
            titulo = titulo,
            texto = $"Los vecinos están hartos de la basura y el olor (Comunidad {Comunidad:0}%).",
            imagen = "manifestantes.png",
            botonA = $"Pagar bono -${bonoProtesta:0}\n+{comunidadPorBono:0}% Comunidad",
            accionA = () =>
            {
                if (Alcanza(bonoProtesta)) { Dinero -= bonoProtesta; CambiarComunidad(comunidadPorBono); }
                else CambiarComunidad(-castigoProtesta);
                despues?.Invoke();
            },
            botonB = $"No pagar\n-{castigoProtesta:0}% Comunidad",
            accionB = () => { CambiarComunidad(-castigoProtesta); despues?.Invoke(); }
        };
    }

    /// <summary>Marca que el jugador hizo algo (reinicia el contador de inactividad).</summary>
    void Hice() => TiempoSinHacerNada = 0f;

    // =================================================================== FIN DEL DÍA Y EVENTOS
    void TerminarDia()
    {
        if (Dia >= diasParaGanar)
        {
            Terminar(TieneMaquina ? CausaFin.Victoria : CausaFin.SinMaquina);
            return;
        }
        var t = EventoDelDia();
        // Consejo (no obliga): si hoy no mejoraste nada y todavía hay mejoras disponibles
        if (!mejoroHoy && HayMejoraPendiente)
            t.texto += "\n\nConsejo: hoy no mejoraste nada. Revisa la lancha, los desvisceradores o la máquina.";
        Mostrar(t);
    }

    /// <summary>Elige la tarjeta de evento del día (las condiciones tienen prioridad).</summary>
    Tarjeta EventoDelDia()
    {
        string fin = $"FIN DEL DÍA {Dia}";
        if (Agua < umbralProfepa)
        {
            float multa = Mathf.Round(Dinero * multaProfepa);
            return new Tarjeta
            {
                titulo = fin + ": INSPECCIÓN DE PROFEPA",
                texto = $"El agua de la laguna está muy contaminada ({Agua:0}%).\nMulta: {multaProfepa * 100:0}% de tu dinero (-${multa:N0}).",
                imagen = "inspector_profepa.png",
                botonA = "Pagar multa",
                accionA = () => { Dinero -= multa; Amanecer(); }
            };
        }
        if (Comunidad < umbralProtesta) return TarjetaProtesta(fin + ": PROTESTA VECINAL", Amanecer);
        if (Random.value < 0.5f)
            return new Tarjeta
            {
                titulo = fin + ": ¡DERRAME DE PETRÓLEO!",
                texto = $"Una fuga en la Sonda de Campeche llegó a la laguna.\nCalidad del Agua -{castigoDerrame:0}%.",
                imagen = "evento_petroleo.png",
                botonA = "Entendido",
                accionA = () => { CambiarAgua(-castigoDerrame); Amanecer(); }
            };
        return new Tarjeta
        {
            titulo = fin + ": PESCA INVASIVA",
            texto = "Barcos de fuera arrasan con la mojarra.\nMañana pescas la mitad de rápido.",
            imagen = "evento_invasiva.png",
            botonA = "Entendido",
            accionA = () => { Amanecer(); PescaInvasivaHoy = true; }
        };
    }

    /// <summary>Empieza el día siguiente: regeneración del agua, contadores en cero y aviso grande.</summary>
    void Amanecer()
    {
        if (RevisarDerrota()) return;
        if (Agua > 50f) CambiarAgua(regeneracionAgua);
        // Castigo por no haber limpiado las calles el día que terminó (antes de reiniciar la bandera)
        if (!LimpioCallesHoy)
        {
            CambiarComunidad(-castigoNoLimpiarCalles);
            OnAviso?.Invoke($"¡No limpiaste las calles! Vecinos molestos -{castigoNoLimpiarCalles:0}%", false);
        }
        Dia++;
        TiempoDia = duracionDia;
        PescaHoy = 0f; tramosSobrepesca = 0; TiempoSinHacerNada = 0f;
        PescaInvasivaHoy = false; PlayaUsadaHoy = false; LimpioCallesHoy = false; mejoroHoy = false;
        compostaVendidaHoy = 0f;
        AnunciarDia();
    }

    void Mostrar(Tarjeta t)
    {
        esperandoTarjeta = true;
        var a = t.accionA; var b = t.accionB;
        t.accionA = () => { esperandoTarjeta = false; a?.Invoke(); };
        if (b != null) t.accionB = () => { esperandoTarjeta = false; b(); };
        OnTarjeta?.Invoke(t);
    }

    // =================================================================== BARRAS Y FIN
    public void CambiarAgua(float delta) => Agua = Mathf.Clamp(Agua + delta, 0f, 100f);
    public void CambiarComunidad(float delta) => Comunidad = Mathf.Clamp(Comunidad + delta, 0f, 100f);

    bool RevisarDerrota()
    {
        if (!JuegoActivo) return true;
        bool sinNadaQueVender = MojarraCruda + MojarraLimpia <= 0.01f && !(TieneMaquina && Visceras > 0.01f) && !Pescando;
        if (Comunidad <= 0f) { Terminar(CausaFin.Comunidad); return true; }
        if (Agua <= 0f) { Terminar(CausaFin.Agua); return true; }
        if (Dinero <= 0f || (!Alcanza(costoViaje) && sinNadaQueVender)) { Terminar(CausaFin.Quiebra); return true; }
        return false;
    }

    void Terminar(CausaFin c)
    {
        Causa = c;
        JuegoActivo = false;
        OnFin?.Invoke(c);
    }

    /// <summary>Solo para pruebas: fuerza valores sin pasar por las reglas.</summary>
    public void Depurar(float dinero, float comunidad, float agua)
    {
        Dinero = dinero; Comunidad = comunidad; Agua = agua;
        estadoAgua = estadoComunidad = 0; protestaLanzada = true;   // sin avisos/protesta automáticos en la prueba
    }
    public void DepurarTerminarDia() { TiempoDia = 0.01f; }
    public void DepurarVisceras(float kg) { Visceras = kg; }
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace ExtendedSABR.Core.Models
{
    // ─────────────────────────────────────────────────────────────
    //  SabrParameters
    //  Les 4 matrices fondamentales du modèle SABR.
    //  Contrairement aux modèles linéaires de smile qui nécessitaient
    //  autant de matrices que de strikes désirés, SABR réduit à 4
    //  paramètres — d'où son avantage computationnel majeur.
    // ─────────────────────────────────────────────────────────────
    public sealed class SabrParameters
    {
        /// <summary>
        /// Sigma — volatilité initiale. Processus stochastique lognormal.
        /// Dans l'hypothèse 1.1 : σ = α / R₀^(1-β)
        /// </summary>
        public double Sigma { get; }

        /// <summary>
        /// Alpha — niveau de volatilité forward initiale.
        /// Suit un processus normalisé unidimensionnel : α(t) = α · y(t)
        /// </summary>
        public double Alpha { get; }

        /// <summary>
        /// Beta — comportement CEV (Constant Elasticity of Variance).
        /// Compris entre 0 et 1 par convention économique.
        /// β = 0 → modèle normal (Bachelier)
        /// β = 1 → modèle lognormal (Black)
        /// C'est autour de β → 0 que les singularités apparaissent.
        /// </summary>
        public double Beta { get; }

        /// <summary>
        /// Rho — corrélation entre le sous-jacent R(t) et sa volatilité α(t).
        /// Rho ∈ [-1, 1]. Un rho négatif génère le skew observé sur les
        /// marchés de taux (smile asymétrique).
        /// </summary>
        public double Rho { get; }

        /// <summary>
        /// Nu — vol-of-vol (volatilité de la volatilité). Parfois noté volvol.
        /// Contrôle la courbure (convexité) du smile.
        /// </summary>
        public double Nu { get; }

        public SabrParameters(double sigma, double alpha, double beta, double rho, double nu)
        {
            if (alpha <= 0) throw new ArgumentOutOfRangeException(nameof(alpha), "Alpha must be strictly positive.");
            if (beta < 0 || beta > 1) throw new ArgumentOutOfRangeException(nameof(beta), "Beta must be in [0,1].");
            if (Math.Abs(rho) > 1) throw new ArgumentOutOfRangeException(nameof(rho), "Rho must be in [-1,1].");
            if (nu < 0) throw new ArgumentOutOfRangeException(nameof(nu), "Nu (vol-of-vol) must be non-negative.");

            Sigma = sigma;
            Alpha = alpha;
            Beta = beta;
            Rho = rho;
            Nu = nu;
        }

        public override string ToString() =>
            $"σ={Sigma:F4} α={Alpha:F4} β={Beta:F4} ρ={Rho:F4} ν={Nu:F4}";
    }

    // ─────────────────────────────────────────────────────────────
    //  RateCurve
    //  Représentation d'une courbe de taux avec gestion des taux
    //  forward — dont potentiellement négatifs (raison d'être du
    //  projet Extended SABR).
    // ─────────────────────────────────────────────────────────────
    public sealed class RateCurve
    {
        private readonly SortedDictionary<double, double> _pillars;

        public string Name { get; }
        public string Currency { get; }

        public RateCurve(string name, string currency)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Currency = currency ?? throw new ArgumentNullException(nameof(currency));
            _pillars = new SortedDictionary<double, double>();
        }

        /// <summary>
        /// Ajoute un pilier (maturité en années, taux zéro-coupon).
        /// Le taux peut être négatif — c'est précisément le cas d'usage
        /// que le modèle Extended SABR doit gérer.
        /// </summary>
        public void AddPillar(double maturityYears, double rate)
        {
            if (maturityYears <= 0)
                throw new ArgumentOutOfRangeException(nameof(maturityYears));
            _pillars[maturityYears] = rate;
        }

        /// <summary>
        /// Retourne tous les taux forward instantanés calculés à partir
        /// des taux zéro-coupon par la formule classique.
        /// Certains peuvent être négatifs — c'est le cas que nous traitons.
        /// </summary>
        public IReadOnlyList<(double Maturity, double ForwardRate)> GetForwardRates()
        {
            var pillars = _pillars.ToList();
            var result = new List<(double, double)>(pillars.Count);

            for (int i = 0; i < pillars.Count - 1; i++)
            {
                double t1 = pillars[i].Key;
                double t2 = pillars[i + 1].Key;
                double r1 = pillars[i].Value;
                double r2 = pillars[i + 1].Value;

                // Taux forward entre t1 et t2 :
                // f(t1, t2) = (r2·t2 - r1·t1) / (t2 - t1)
                double forward = (r2 * t2 - r1 * t1) / (t2 - t1);
                result.Add((t1, forward));
            }

            // Dernier pilier : forward = taux zéro
            if (pillars.Count > 0)
                result.Add((pillars[pillars.Count - 1].Key, pillars[pillars.Count - 1].Value));

            return result;
        }

        /// <summary>
        /// Indique si la courbe contient des taux forward négatifs.
        /// Si oui, le moteur hybride Extended SABR sera activé.
        /// </summary>
        public bool HasNegativeForwardRates()
            => GetForwardRates().Any(p => p.ForwardRate < 0);

        /// <summary>
        /// Interpolation linéaire du taux zéro-coupon à une maturité donnée.
        /// </summary>
        public double InterpolateRate(double maturityYears)
        {
            var pillars = _pillars.ToList();
            if (pillars.Count == 0) throw new InvalidOperationException("Empty rate curve.");

            if (maturityYears <= pillars[0].Key) return pillars[0].Value;
            if (maturityYears >= pillars[pillars.Count - 1].Key)
                return pillars[pillars.Count - 1].Value;

            for (int i = 0; i < pillars.Count - 1; i++)
            {
                if (maturityYears >= pillars[i].Key && maturityYears <= pillars[i + 1].Key)
                {
                    double alpha = (maturityYears - pillars[i].Key) /
                                   (pillars[i + 1].Key - pillars[i].Key);
                    return pillars[i].Value * (1 - alpha) + pillars[i + 1].Value * alpha;
                }
            }

            return pillars[pillars.Count - 1].Value;
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  SmilePoint
    //  Un point du smile de volatilité : (strike, vol implicite).
    //  L'ensemble des SmilePoints sur une gamme de strikes constitue
    //  le smile que le modèle Extended SABR cherche à calculer et
    //  à couvrir (vega risk / smile risk).
    // ─────────────────────────────────────────────────────────────
    public sealed class SmilePoint
    {
        /// <summary>Strike en termes absolus (ex : 0.02 = 2%).</summary>
        public double Strike { get; }

        /// <summary>
        /// Volatilité implicite (normée Bachelier pour les taux)
        /// calculée par inversion BBF du modèle Extended SABR.
        /// </summary>
        public double ImpliedVolatility { get; }

        /// <summary>Maturité de l'option (en années).</summary>
        public double Maturity { get; }

        /// <summary>
        /// Indique si ce point requiert β locale (taux négatif).
        /// Utilisé par le moteur hybride pour le reporting.
        /// </summary>
        public bool UsedLocalBeta { get; }

        public SmilePoint(double strike, double impliedVolatility, double maturity, bool usedLocalBeta = false)
        {
            Strike = strike;
            ImpliedVolatility = impliedVolatility;
            Maturity = maturity;
            UsedLocalBeta = usedLocalBeta;
        }

        public bool IsInTheMoney(double forwardRate) => Strike < forwardRate;
        public bool IsAtTheMoney(double forwardRate) => Math.Abs(Strike - forwardRate) < 1e-6;

        public override string ToString() =>
            $"K={Strike:P2} σ_impl={ImpliedVolatility:P4} T={Maturity:F2}Y" +
            (UsedLocalBeta ? " [β_locale]" : "");
    }

    // ─────────────────────────────────────────────────────────────
    //  SmileResult
    //  Résultat complet d'un calcul de smile sur une maturité.
    // ─────────────────────────────────────────────────────────────
    public sealed class SmileResult
    {
        public double Maturity { get; }
        public double ForwardRate { get; }
        public IReadOnlyList<SmilePoint> Points { get; }
        public SabrParameters Parameters { get; }
        public bool IsExtendedSabr { get; }

        public SmileResult(double maturity, double forwardRate, IReadOnlyList<SmilePoint> points,
            SabrParameters parameters, bool isExtendedSabr)
        {
            Maturity = maturity;
            ForwardRate = forwardRate;
            Points = points ?? throw new ArgumentNullException(nameof(points));
            Parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
            IsExtendedSabr = isExtendedSabr;
        }

        /// <summary>
        /// Volatilité à la monnaie (ATM) — point le plus bas du smile.
        /// </summary>
        public double AtmVolatility =>
            Points.OrderBy(p => Math.Abs(p.Strike - ForwardRate)).First().ImpliedVolatility;

        public override string ToString() =>
            $"T={Maturity:F2}Y F={ForwardRate:P2} ATM_σ={AtmVolatility:P4} " +
            $"[{(IsExtendedSabr ? "Extended SABR" : "SABR Standard")}]";
    }
}

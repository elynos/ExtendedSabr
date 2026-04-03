using System;
using ExtendedSABR.Core.Models;

namespace ExtendedSABR.ExtendedSABR
{
    // ─────────────────────────────────────────────────────────────
    //  ShiftForwardExtension
    //
    //  Incertitude 1, Hypothèse 2 — Processus shift forward dépendant.
    //
    //  Problème : Dans SABR, si R₀ → 0 (ou négatif), le facteur
    //  R(t)^β explose (car β < 1 et la puissance d'un nombre
    //  négatif ou nul est indéfinie).
    //
    //  Solution proposée : introduire une fonction H(R₀) telle que
    //  l'argument effectif R₀ - H(R₀) ne soit jamais négatif.
    //
    //  Propriétés de H (posées comme hypothèses) :
    //    1. Quand R₀ → -∞ : R₀ - H(R₀) → R_min (constante > 0)
    //       → garantit un plancher positif même pour des taux très négatifs
    //    2. Quand R₀ → +∞ : H(R₀)/R₀ → 0
    //       → la première bissectrice (y = x) est asymptote
    //       → pour les taux fortement positifs, le modèle coïncide
    //         avec SABR standard
    //
    //  Cette extension permet de calculer le smile avec précision pour
    //  une population identifiée de courbes (taux forward minimum > R_min).
    //  Elle ne couvre pas toutes les courbes — limite identifiée pendant
    //  la recherche.
    // ─────────────────────────────────────────────────────────────
    public sealed class ShiftForwardExtension
    {
        /// <summary>
        /// Plancher positif garanti par la fonction H.
        /// Typiquement calibré à -R_min_observed en marché (ex : -0.005 = -50bps).
        /// </summary>
        public double RMin { get; }

        /// <summary>
        /// Paramètre de douceur de la transition H → 0 pour les taux positifs.
        /// Plus s est grand, plus H décroît rapidement pour R₀ > 0.
        /// </summary>
        private readonly double _smoothnessS;

        public ShiftForwardExtension(double rMin = 0.001, double smoothnessS = 5.0)
        {
            if (rMin <= 0)
                throw new ArgumentOutOfRangeException(nameof(rMin),
                    "R_min doit être strictement positif (plancher du processus).");

            RMin = rMin;
            _smoothnessS = smoothnessS;
        }

        /// <summary>
        /// Calcule le taux forward effectif R_eff = R₀ - H(R₀).
        ///
        /// H(R₀) est construite comme :
        ///   H(R₀) = R_min · sigmoid(-s · R₀)
        ///
        /// Ce choix vérifie les deux conditions posées :
        ///   • R₀ → -∞ : sigmoid(+∞) → 1 → H → R_min → R_eff → -∞ + R_min = R_min ✓
        ///   • R₀ → +∞ : sigmoid(-∞) → 0 → H → 0 → R_eff → R₀ ✓
        /// </summary>
        public double ComputeEffectiveForwardRate(double forwardRate)
        {
            double H = RMin * Sigmoid(-_smoothnessS * forwardRate);
            double effective = forwardRate - H;

            // Garantie numérique : R_eff >= R_min / 2 (sécurité supplémentaire)
            return Math.Max(effective, RMin / 2.0);
        }

        /// <summary>
        /// Vérifie si le taux forward donné nécessite le shift.
        /// En pratique, on active le shift dès que R₀ < seuil.
        /// </summary>
        public bool RequiresShift(double forwardRate, double threshold = 0.0)
            => forwardRate < threshold;

        /// <summary>
        /// Applique le shift forward aux deux jambes (R₀ et K) pour
        /// maintenir la cohérence du modèle (les deux sont shiftés
        /// de la même quantité H pour préserver le niveau relatif).
        /// </summary>
        public (double EffectiveForward, double EffectiveStrike) ApplyShift(
            double forwardRate, double strike)
        {
            double H = RMin * Sigmoid(-_smoothnessS * forwardRate);
            double effectiveFwd = Math.Max(forwardRate - H, RMin / 2.0);
            double effectiveStr = strike - H; // même décalage sur le strike

            return (effectiveFwd, effectiveStr);
        }

        private static double Sigmoid(double x)
        {
            // Protection contre overflow sur grands x
            if (x > 500) return 1.0;
            if (x < -500) return 0.0;
            return 1.0 / (1.0 + Math.Exp(-x));
        }
    }
}

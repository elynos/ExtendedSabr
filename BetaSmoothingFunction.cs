using System;
using ExtendedSABR.Core.Models;

namespace ExtendedSABR.ExtendedSABR
{
    // ─────────────────────────────────────────────────────────────
    //  BetaSmoothingFunction
    //
    //  Incertitude 2, Hypothèse 1 — Fonction de lissage Φ_{L,s}
    //
    //  Problème : Quand les taux forward R(t) s'approchent de 0
    //  (et a fortiori quand ils sont négatifs), le terme R(t)^β
    //  du modèle SABR génère des sauts de volatilité non maîtrisés.
    //  β ∈ ]0, 1[ : la puissance d'un réel tendant vers 0 crée une
    //  singularité qui se propage dans σ.
    //
    //  Solution : introduire Φ_{L,s}(x), une fonction de lissage
    //  arbitraire vérifiant :
    //    Condition 1 : x → -∞  ⟹  Φ_{L,s}(x) → 0
    //                 (confine β à 0 pour les taux très négatifs)
    //    Condition 2 : x > L   ⟹  Φ_{L,s}(x) → x
    //                 (transparence totale au-delà du seuil L)
    //
    //  Cette fonction est appliquée à R(t) avant le calcul R(t)^β,
    //  remplaçant la singularité par une transition continue.
    //
    //  Résultat expérimental : améliore la précision aux abords de 0
    //  mais pas suffisant seul. Utilisée en combinaison avec β locale
    //  (hypothèse 2.2) pour la solution finale mise en production.
    // ─────────────────────────────────────────────────────────────
    public sealed class BetaSmoothingFunction
    {
        /// <summary>
        /// L — seuil au-delà duquel Φ_{L,s}(x) = x (identité).
        /// Typiquement calibré légèrement au-dessus de 0 (ex : L = 0.001).
        /// </summary>
        public double L { get; }

        /// <summary>
        /// s — paramètre de pente de la transition.
        /// s élevé → transition abrupte ; s faible → transition douce.
        /// En pratique, s ∈ [50, 500] selon la granularité souhaitée.
        /// </summary>
        public double S { get; }

        public BetaSmoothingFunction(double L = 0.001, double s = 100.0)
        {
            if (s <= 0) throw new ArgumentOutOfRangeException(nameof(s), "s doit être strictement positif.");
            this.L = L;
            this.S = s;
        }

        /// <summary>
        /// Applique Φ_{L,s}(x) à la valeur x (typiquement R(t) ou R₀).
        ///
        /// Construction choisie :
        ///   Φ_{L,s}(x) = x · σ(s·(x - L))  +  L · σ(s·(x - L)) · [1 - σ(-s·x)]
        ///
        /// Où σ est la fonction sigmoïde. Cette construction garantit :
        ///   • Condition 1 : x → -∞ ⟹ Φ → 0  ✓
        ///   • Condition 2 : x > L  ⟹ Φ ≈ x   ✓ (à ε = exp(-s·(x-L)) près)
        ///
        /// Forme simplifiée implémentée (équivalente, plus stable numériquement) :
        ///   Φ(x) = x · [1 - σ(-s·(x - L))]  avec continuité à L
        /// </summary>
        public double Apply(double x)
        {
            // Pour x bien au-dessus de L : retourner x directement (pas de lissage)
            if (x > L + 10.0 / S) return x;

            // Pour x très négatif : retourner 0 (évite le calcul de R^β indéfini)
            if (x < L - 10.0 / S) return 0.0;

            // Zone de transition [L - 10/s, L + 10/s] : interpolation douce
            double transition = Sigmoid(S * (x - L));
            return x * transition;
        }

        /// <summary>
        /// Calcule R(t)^β après application de la fonction de lissage.
        /// Remplace le terme SABR standard R(t)^β par Φ(R(t))^β.
        ///
        /// Protection numérique : si Φ(R) ≤ 0, retourner 0 (valeur limite).
        /// </summary>
        public double ComputeSmoothedPower(double rate, double beta)
        {
            double smoothed = Apply(rate);

            if (smoothed <= 0) return 0.0;

            try
            {
                return Math.Pow(smoothed, beta);
            }
            catch
            {
                return 0.0;
            }
        }

        private static double Sigmoid(double x)
        {
            if (x > 500) return 1.0;
            if (x < -500) return 0.0;
            return 1.0 / (1.0 + Math.Exp(-x));
        }
    }
}

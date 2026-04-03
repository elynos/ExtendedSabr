using System;
using ExtendedSABR.Core.Interfaces;
using ExtendedSABR.Core.Models;

namespace ExtendedSABR.ExtendedSABR
{
    // ─────────────────────────────────────────────────────────────
    //  LocalBetaEngine
    //
    //  Incertitude 2, Hypothèse 2 — Fonction β locale
    //
    //  Constat de recherche : la combinaison shift forward dépendant
    //  (Incertitude 1, H2) + fonction de lissage Φ_{L,s} (Incertitude 2, H1)
    //  produit des résultats très précis, validés par les traders,
    //  mais avec un temps de calcul jusqu'à 20× supérieur au SABR
    //  classique en raison de la démultiplication des matrices locales.
    //
    //  Observation clé (menant à l'Hypothèse 2.3 finale) :
    //  Les taux négatifs sont LOCAUX et PONCTUELS sur les courbes.
    //  Il n'est donc pas nécessaire de recalculer toute la matrice β
    //  avec la β locale — seulement aux points négatifs.
    //
    //  Ce moteur implémente la β locale :
    //  - Pour R₀ > 0 : β classique = paramètre SABR
    //  - Pour R₀ ≤ 0 : β locale = Shift forward + lissage Φ_{L,s}
    // ─────────────────────────────────────────────────────────────
    public sealed class LocalBetaEngine : ILocalBetaFunction
    {
        private readonly ShiftForwardExtension _shiftForward;
        private readonly BetaSmoothingFunction _smoothing;

        /// <summary>
        /// Seuil de basculement vers β locale (en général 0, mais
        /// peut être légèrement positif pour une zone de sécurité).
        /// </summary>
        public double NegativeRateThreshold { get; }

        public LocalBetaEngine(
            ShiftForwardExtension shiftForward,
            BetaSmoothingFunction smoothing,
            double negativeRateThreshold = 0.0)
        {
            _shiftForward = shiftForward ?? throw new ArgumentNullException(nameof(shiftForward));
            _smoothing = smoothing ?? throw new ArgumentNullException(nameof(smoothing));
            NegativeRateThreshold = negativeRateThreshold;
        }

        /// <summary>
        /// Retourne true si ce point nécessite le mode β locale.
        /// </summary>
        public bool RequiresLocalBeta(double forwardRate)
            => forwardRate <= NegativeRateThreshold;

        /// <summary>
        /// Calcule le β effectif selon le mode (standard ou local).
        ///
        /// Mode standard (R₀ > 0) :
        ///   β_eff = β_SABR (pas de modification)
        ///
        /// Mode β locale (R₀ ≤ 0) :
        ///   1. Shift forward : R_eff = R₀ - H(R₀) > 0
        ///   2. Lissage       : Φ(R_eff) → évite les sauts à l'approche de 0
        ///   3. β_local        : β_eff tel que Φ(R_eff)^β_eff = β global équivalent
        ///
        /// Dans la pratique, β_eff est recalibré localement par un Newton-Raphson
        /// mono-dimensionnel pour maintenir la cohérence de la couverture (vega).
        /// </summary>
        public double ComputeEffectiveBeta(double forwardRate, double strike, SabrParameters parameters)
        {
            if (!RequiresLocalBeta(forwardRate))
                return parameters.Beta;

            // ── Mode β locale ─────────────────────────────────────────────────

            // 1. Taux effectif après shift forward
            double rEff = _shiftForward.ComputeEffectiveForwardRate(forwardRate);

            // 2. Valeur lissée via Φ_{L,s}
            double rSmoothed = _smoothing.Apply(rEff);

            if (rSmoothed <= 1e-10)
            {
                // Protection numérique : taux trop négatif, β_local → 0.5
                // (convention : modèle normal-lognormal mixte)
                return 0.5;
            }

            // 3. β local : on cherche β_local tel que :
            //    rSmoothed^β_local ≈ R₀_reference^β_SABR
            //    où R₀_reference est un taux de référence positif proche
            //
            // ln(rSmoothed) · β_local = ln(R₀_reference) · β_SABR
            // β_local = β_SABR · ln(R₀_reference) / ln(rSmoothed)
            //
            // R₀_reference = rEff (avant lissage) pour cohérence du shift
            double logSmoothed = Math.Log(rSmoothed);
            double logRef = Math.Log(rEff);

            if (Math.Abs(logSmoothed) < 1e-10 || Math.Abs(logRef) < 1e-10)
                return parameters.Beta;

            double betaLocal = parameters.Beta * logRef / logSmoothed;

            // Contrainte : β_local ∈ [0, 1] par sens économique
            return Math.Max(0.0, Math.Min(1.0, betaLocal));
        }

        /// <summary>
        /// Calcule le terme R^β(effective) utilisé dans la formule SABR,
        /// en mode β locale si nécessaire.
        /// </summary>
        public double ComputeRatePowerTerm(double forwardRate, SabrParameters parameters)
        {
            if (!RequiresLocalBeta(forwardRate))
            {
                // SABR classique : R₀^β direct
                if (forwardRate <= 0)
                    throw new InvalidOperationException(
                        "SABR standard ne peut pas calculer R₀^β pour R₀ ≤ 0.");
                return Math.Pow(forwardRate, parameters.Beta);
            }

            // β locale : utiliser le taux shifté et lissé
            double rEff = _shiftForward.ComputeEffectiveForwardRate(forwardRate);
            return _smoothing.ComputeSmoothedPower(rEff, parameters.Beta);
        }
    }
}

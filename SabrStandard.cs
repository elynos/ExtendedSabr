using System;
using System.Collections.Generic;
using System.Linq;
using ExtendedSABR.Core.Interfaces;
using ExtendedSABR.Core.Models;

namespace ExtendedSABR.SABR
{
    // ─────────────────────────────────────────────────────────────
    //  SabrStandard
    //
    //  Implémentation du modèle SABR dans sa variante Hagan (2002).
    //  Cette formule asymptotique est la référence de l'industrie :
    //  vitesse de convergence supérieure au SABR standard mais
    //  toujours incompatible avec les taux négatifs.
    //
    //  Le modèle SABR est défini par le système EDS :
    //    dR(t) = α(t) · R(t)^β · dW₁(t)
    //    dα(t) = ν · α(t) · dW₂(t)
    //    dW₁ · dW₂ = ρ · dt
    //
    //  La formule Hagan fournit σ_impl(K, F, T) en forme fermée
    //  (approximation asymptotique du 1er ordre).
    // ─────────────────────────────────────────────────────────────
    public sealed class SabrStandard : ISabrModel
    {
        public string ModelName => "SABR Hagan (2002)";

        /// <summary>
        /// Formule Hagan asymptotique pour la volatilité implicite lognormale.
        /// Valide pour F, K > 0. Invalide pour taux négatifs (voir ExtendedSabrEngine).
        /// </summary>
        public double ComputeImpliedVolatility(double forwardRate, double strike,
            double maturity, SabrParameters p)
        {
            double F = forwardRate;
            double K = strike;
            double T = maturity;
            double alpha = p.Alpha;
            double beta = p.Beta;
            double rho = p.Rho;
            double nu = p.Nu;

            // Cas ATM (F ≈ K) : formule simplifiée pour éviter 0/0
            if (Math.Abs(F - K) < 1e-7)
                return ComputeAtmVolatility(F, T, alpha, beta, rho, nu);

            double FK = F * K;
            double FKpow = Math.Pow(FK, (1 - beta) / 2.0);

            // ── Terme z ───────────────────────────────────────────────────────
            double logFK = Math.Log(F / K);
            double z = (nu / alpha) * FKpow * logFK;

            // ── Terme x(z) ────────────────────────────────────────────────────
            // x(z) = ln[(√(1 - 2ρz + z²) + z - ρ) / (1 - ρ)]
            double xz = ComputeX(z, rho);

            // ── Numérateur : terme de volatilité de base ──────────────────────
            // α / [F·K^((1-β)/2) · (1 + (1-β)²/24·ln²(F/K) + (1-β)⁴/1920·ln⁴(F/K))]
            double oneMinusBeta = 1 - beta;
            double ln2 = logFK * logFK;
            double ln4 = ln2 * ln2;

            double denom1 = FKpow * (1.0
                + (oneMinusBeta * oneMinusBeta / 24.0) * ln2
                + (Math.Pow(oneMinusBeta, 4) / 1920.0) * ln4);

            double numerator = alpha / denom1;

            // ── Terme z/x(z) ─────────────────────────────────────────────────
            double zOverX = Math.Abs(xz) < 1e-10 ? 1.0 : z / xz;

            // ── Terme correctif Hagan (ordre 1 en T) ─────────────────────────
            // {1 + [(1-β)²/24 · α²/(F·K)^(1-β) + ρβνα/(4·(F·K)^((1-β)/2))
            //        + (2-3ρ²)/24·ν²] · T}
            double correction = 1.0
                + (
                    (oneMinusBeta * oneMinusBeta / 24.0) * alpha * alpha / Math.Pow(FK, oneMinusBeta)
                    + (rho * beta * nu * alpha) / (4.0 * FKpow)
                    + ((2.0 - 3.0 * rho * rho) / 24.0) * nu * nu
                  ) * T;

            return numerator * zOverX * correction;
        }

        // ── Cas ATM : F = K ───────────────────────────────────────────────────
        // σ_ATM = α/(F^(1-β)) · {1 + [(1-β)²/24·α²/F^(2(1-β))
        //          + ρβνα/(4F^(1-β)) + (2-3ρ²)/24·ν²] · T}
        private static double ComputeAtmVolatility(double F, double T,
            double alpha, double beta, double rho, double nu)
        {
            double oneMinusBeta = 1 - beta;
            double Fb = Math.Pow(F, oneMinusBeta);

            double baseVol = alpha / Fb;

            double correction = 1.0
                + (
                    (oneMinusBeta * oneMinusBeta / 24.0) * (alpha * alpha) / (Fb * Fb)
                    + (rho * beta * nu * alpha) / (4.0 * Fb)
                    + ((2.0 - 3.0 * rho * rho) / 24.0) * nu * nu
                  ) * T;

            return baseVol * correction;
        }

        // ── x(z) = ln[(√(1 - 2ρz + z²) + z - ρ) / (1 - ρ)] ─────────────────
        private static double ComputeX(double z, double rho)
        {
            double inner = Math.Sqrt(1.0 - 2.0 * rho * z + z * z) + z - rho;
            if (inner <= 0) return z; // protection numérique
            return Math.Log(inner / (1.0 - rho));
        }

        /// <summary>
        /// Calcule le smile complet sur une gamme de strikes.
        /// Uniquement valide pour R₀ > 0 — sinon utiliser HybridSabrEngine.
        /// </summary>
        public SmileResult ComputeSmile(double forwardRate, IReadOnlyList<double> strikes,
            double maturity, SabrParameters parameters)
        {
            if (forwardRate <= 0)
                throw new InvalidOperationException(
                    "SABR Standard ne supporte pas les taux forwards négatifs. " +
                    "Utiliser HybridSabrEngine (Extended SABR).");

            var points = strikes
                .Select(k => new SmilePoint(
                    strike: k,
                    impliedVolatility: ComputeImpliedVolatility(forwardRate, k, maturity, parameters),
                    maturity: maturity,
                    usedLocalBeta: false))
                .ToList();

            return new SmileResult(maturity, forwardRate, points, parameters, isExtendedSabr: false);
        }
    }
}

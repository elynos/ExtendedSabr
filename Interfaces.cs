using System.Collections.Generic;
using ExtendedSABR.Core.Models;

namespace ExtendedSABR.Core.Interfaces
{
    /// <summary>
    /// Interface commune à SABR standard, SABR Hagan et Extended SABR.
    /// Permet une substitution transparente selon la présence de taux négatifs.
    /// </summary>
    public interface ISabrModel
    {
        /// <summary>
        /// Calcule la volatilité implicite pour un strike et une maturité donnés.
        /// </summary>
        /// <param name="forwardRate">Taux forward R₀ (peut être négatif dans Extended SABR).</param>
        /// <param name="strike">Strike de l'option.</param>
        /// <param name="maturity">Maturité en années.</param>
        /// <param name="parameters">Paramètres SABR calibrés.</param>
        /// <returns>Volatilité implicite (normée Bachelier).</returns>
        double ComputeImpliedVolatility(double forwardRate, double strike, double maturity,
            SabrParameters parameters);

        /// <summary>
        /// Calcule le smile complet sur une gamme de strikes.
        /// </summary>
        SmileResult ComputeSmile(double forwardRate, IReadOnlyList<double> strikes,
            double maturity, SabrParameters parameters);

        string ModelName { get; }
    }

    /// <summary>
    /// Interface pour l'inversion du modèle : calcul de la volatilité implicite
    /// à partir d'un modèle de volatilité locale.
    /// Implémentée par la technique BBF (Berestycki, Busca, Florent).
    /// </summary>
    public interface IVolatilityInverter
    {
        /// <summary>
        /// Déduit la volatilité normale (Bachelier) implicite depuis une
        /// volatilité locale, par approximation asymptotique BBF.
        /// Applicable ici à un modèle hybride « presque » continu.
        /// </summary>
        double InvertToImpliedVol(double localVol, double forwardRate, double strike,
            double maturity, SabrParameters parameters);
    }

    /// <summary>
    /// Interface pour la fonction β locale, activée ponctuellement
    /// lors de la détection de taux forward négatif.
    /// </summary>
    public interface ILocalBetaFunction
    {
        /// <summary>
        /// Calcule le β effectif au point (R₀, strike).
        /// Pour les taux positifs : retourne le β global du modèle SABR.
        /// Pour les taux négatifs : applique le shift forward + lissage.
        /// </summary>
        double ComputeEffectiveBeta(double forwardRate, double strike, SabrParameters parameters);

        bool RequiresLocalBeta(double forwardRate);
    }
}

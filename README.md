# Extended SABR — Smile de Volatilité avec Taux Négatifs

**C# — .NET Framework 4.8**  
Sujet de recherche conduit dans le cadre du CIR, 2015 S2 – 2016 – 2017  
CIR référence : *Extended SABR — Calcul du smile de volatilité pour taux négatifs*  
Responsable : James Nidd | ETP : Vincent LOUIS

---

## Contexte

La volatilité est un des concepts les plus complexes en mathématiques financières. Trois familles de modèles se sont confrontées pendant plusieurs décennies :

- **Volatilité historique** : déviation standard des performances logarithmées quotidiennes, calibrée selon l'horizon du trader (annuel pour les government bond traders, trimestriel pour les swapers, mensuel/bihebdomadaire pour les arbitragistes).
- **Volatilité implicite** : déduite par inversion d'un modèle volatilité-dépendant à partir des prix du marché.
- **Volatilité stochastique** : modélise un retour à la moyenne par des processus aléatoires sur chacun de ses opérandes.

L'étude de la variation de la volatilité stochastique révèle un **smile** lorsqu'on en fait varier les paramètres. Chaque couverture de risque devant être réévaluée en fonction des mouvements du marché, l'objectif est de calculer, couvrir et anticiper ce smile de volatilité — quelle que soit la direction du marché.

---

## Objectif de recherche

Calculer le **risque inhérent au smile de volatilité** via le modèle SABR, et étendre ce modèle pour prendre en charge les **taux d'intérêt négatifs** — une réalité économique depuis le milieu des années 2010.

### Le modèle SABR en bref

Le modèle SABR (Stochastic Alpha Beta Rho) se distingue de ses prédécesseurs par sa réduction à **4 matrices** seulement :

| Paramètre | Rôle |
|-----------|------|
| **σ (Sigma)** | Volatilité (processus stochastique lognormal) |
| **α (Alpha)** | Niveau de volatilité initiale |
| **β (Beta)** | Comportement CEV (Constant Elasticity of Variance) du facteur R(t)^β |
| **ρ (Rho)** | Corrélation entre le sous-jacent et sa volatilité |

Les modèles linéaires précédents nécessitaient autant de matrices que de points de strike désirés — leur précision avait un coût computationnel prohibitif.

### Problématique spécifique

Le modèle SABR (y compris la variante Hagan, plus rapide) repose sur une hypothèse fondamentale : **tous les taux forwards calculés sont strictement positifs**. Cette hypothèse est invalidée dans le contexte de taux négatifs que nous avons connu dès 2015.

L'objectif de ce projet est de lever cette contrainte, d'où la dénomination : **Extended SABR**.

---

## État de l'art

### Processus de diffusion et physique

Les processus de diffusion (chaleur, humidité, micro-organismes) partagent une hypothèse : **l'impossibilité d'un renversement d'état**. Une barre chauffée en son extrémité ne pourra jamais avoir un point plus froid que son état initial.

En finance, les taux négatifs violent cette hypothèse : on paye des emprunteurs pour qu'ils acceptent d'emprunter. Le modèle SABR standard n'accepte pas nativement cette situation.

### Travaux existants

- **SABR Hagan** : convergence significativement plus rapide que le SABR standard, mais toujours incompatible avec les taux négatifs.
- **Tentatives de levée de contrainte** : de nombreuses équipes ont essayé d'inclure les taux négatifs dans leurs modèles SABR. Le simple assouplissement de la contrainte de positivité n'est pas suffisant — des problèmes de convergence subsistent.

### Lacunes identifiées

1. La cause précise du blocage des taux négatifs dans SABR n'avait pas été formellement établie.
2. Aucun modèle ne permettait d'inverser de manière continue un SABR étendu pour obtenir une volatilité implicite.

---

## Incertitudes de recherche

### Incertitude 1 — Levée du verrou des taux négatifs dans SABR

**Problème** : Identifier le point de blocage intrinsèque au modèle SABR face aux taux forwards négatifs.

#### Hypothèse 1.1 — Volatilité lognormale unidimensionnelle
Retour à une volatilité lognormale (Black-Scholes) pour la matrice σ, avec un processus stochastique unidimensionnel sur α uniquement :

```
α(t) = α · y(t)     avec y(t) processus normalisé unidimensionnel
d'où : σ = α / (R₀^(1-β))
```

**Résultat** : Encourageant sur les courbes à taux positifs. Dès que R₀ → 0, σ → ∞ (explosion). Identifie le recalcul de la matrice β comme le goulot d'étranglement computationnel. **Hypothèse réfutée** pour les taux négatifs.

#### Hypothèse 1.2 — Shift forward dépendant (R₀ − H)
Introduction d'une fonction H(R₀) telle que R₀ − H(R₀) ne soit jamais négatif :

- Condition 1 : quand R₀ → −∞, R₀ − H(R₀) → R_min (constante positive)
- Condition 2 : quand R₀ → +∞, la première bissectrice (y = x) est asymptote

**Résultat** : Pas de gain de performance. Calcul précis du smile pour une population de courbes restreinte (taux forward minimum > R_min). **Partiellement acceptée** — ne couvre pas toutes les courbes.

---

### Incertitude 2 — Singularité de β à l'approche de 0

**Problème** : β désigne le comportement CEV (Constant Elasticity of Variance) du facteur local R(t)^β, avec β ∈ ]0, 1[. À l'approche de 0, le modèle génère des sauts de volatilité non maîtrisables.

#### Hypothèse 2.1 — Fonction de lissage Φ_{L,s}
Introduction d'une fonction de lissage arbitraire satisfaisant :

- Condition 1 : quand x → −∞, Φ_{L,s}(x) → 0
- Condition 2 : quand x > L, Φ_{L,s}(x) → x

**Résultat** : Amélioration de la précision aux abords de 0, mais incertitude encore trop importante. Pas de gain de performance (le gain sur les itérations β est absorbé par le coût de la fonction de lissage). **Partiellement acceptée**.

#### Hypothèse 2.2 — Shift forward dépendant + lissage (β locale)
Combinaison du shift forward (Incertitude 1, H2) avec la fonction de lissage. Applicable uniquement à une sous-partie de la matrice β → **β locale**.

**Résultat** : Précision très bonne, validée par les traders, même aux abords de 0. Performance dégradée : temps de calcul jusqu'à **20× supérieur** au calcul unitaire de la matrice entière. **Acceptée sur la précision, rejetée sur les performances**.

#### Hypothèse 2.3 — β hybride : SABR classique + β locale ponctuelle
Observation clé : les taux négatifs sont **locaux et ponctuels** sur les courbes de taux. Proposition : utiliser SABR classique sur l'ensemble de la courbe, et activer β locale **uniquement aux points où un taux négatif est détecté**, avec une interpolation de lissage pour intégrer la β locale dans la matrice globale.

**Résultat** : ✅ **Mis en production.** Temps de calcul acceptés par les traders. Précision validée. Solution hybride retenue.

---

### Incertitude 3 — Inversion du modèle hybride (volatilité implicite)

**Problème** : Un modèle hybride ne dispose pas de fonction d'inversion continue. L'inversion par itération est nécessaire pour obtenir la volatilité implicite (normée Bachelier) à partir de la volatilité locale.

#### Hypothèse 3.1 — Technique BBF (Berestycki, Buscat, Florent)
Application de la technique BBF — conçue pour des modèles localement continus — à notre modèle hybride « presque » continu (continuité assurée uniquement par l'interpolation de lissage).

**Résultat** : ✅ **Performant et précis.** Valide l'application de BBF à des modèles hybrides. Application du modèle Extended SABR sur des courbes avec taux négatifs confirmée.

---

## Progrès accomplis

| Contribution | Statut |
|---|---|
| Identification du verrou β dans SABR face aux taux négatifs | ✅ Nouveau |
| Shift forward dépendant H(R₀) comme extension partielle | ✅ Contribution |
| β locale combinée avec interpolation globale | ✅ **Mis en production** |
| Application de BBF à un modèle hybride « presque » continu | ✅ Extension de l'état de l'art |

Le modèle Extended SABR produit par cette recherche constitue un pas significatif dans la gestion du smile de volatilité pour les courbes de taux à taux négatifs — problème économiquement critique depuis la politique de taux négatifs de la BCE.

---

## Architecture du projet C#

```
ExtendedSABR/
├── Core/
│   ├── Interfaces/
│   │   ├── ISabrModel.cs
│   │   └── IVolatilityInverter.cs
│   └── Models/
│       ├── RateCurve.cs
│       ├── SmilePoint.cs
│       └── SabrParameters.cs
├── SABR/
│   ├── SabrStandard.cs          # SABR classique (Hagan)
│   └── StochasticProcess.cs     # Processus α, β, ρ
├── ExtendedSABR/
│   ├── ShiftForwardExtension.cs # H(R₀) — shift forward dépendant
│   ├── BetaSmoothingFunction.cs # Fonction Φ_{L,s}
│   ├── LocalBetaEngine.cs       # β locale pour taux négatifs
│   └── HybridSabrEngine.cs      # Orchestrateur hybride (production)
├── Inversion/
│   └── BbfImpliedVolatility.cs  # Technique BBF — volatilité implicite
└── Tests/
    └── ExtendedSabrTests.cs
```

---

## Références

- Hagan, P.S., Kumar, D., Lesniewski, A., Woodward, D. (2002). *Managing Smile Risk.* Wilmott Magazine.
- Berestycki, H., Busca, J., Florent, I. (2002). *Asymptotics and Calibration of Local Volatility Models.* Quantitative Finance.
- Black, F. & Scholes, M. (1973). *The Pricing of Options and Corporate Liabilities.*
- Bachelier, L. (1900). *Théorie de la Spéculation.*
- Cox, J., Ingersoll, J., Ross, S. (1985). *A Theory of the Term Structure of Interest Rates.*

using System;
using ExtendedSABR.Tests;

namespace ExtendedSABR
{
    /// <summary>
    /// Point d'entrée — Extended SABR Research Project
    /// ELYNOS — 2015 S2 – 2016 – 2017
    /// Vincent LOUIS — Responsable : James Nidd
    /// </summary>
    class Program
    {
        static void Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.WriteLine();
            Console.WriteLine("Extended SABR — Smile de Volatilité avec Taux Négatifs");
            Console.WriteLine("Recherche R&D — ELYNOS");
            Console.WriteLine();

            ExtendedSabrTests.RunAll();

            Console.WriteLine();
            Console.WriteLine("Appuyez sur Entrée pour quitter...");
            Console.ReadLine();
        }
    }
}

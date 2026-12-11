using MonProfAI.Domain.Entities;

namespace MonProfAI.Infrastructure.Seeding;

/// <summary>Prerequisites written for the lycée programmes.</summary>
public static partial class DevSeedData
{
    private static IEnumerable<PrerequisiteData> MorePrerequisites() => new[]
    {
        // Maths 2nde
        new PrerequisiteData("2nde.arithmetique.premiers", "3e.arithmetique.irreductible"),
        new PrerequisiteData("2nde.variations.affines", "3e.fonctions.affine"),
        new PrerequisiteData("2nde.variations.extremums", "2nde.variations.lecture"),
        new PrerequisiteData("2nde.evolutions.successives", "2nde.evolutions.taux"),
        new PrerequisiteData("2nde.stats.dispersion", "3e.stats.etendue"),
        new PrerequisiteData("2nde.probas.tableaux", "2nde.probas.modele"),
        new PrerequisiteData("2nde.probas.echantillon", "2nde.probas.modele"),
        new PrerequisiteData("2nde.algo.boucles", "2nde.algo.variables"),
        new PrerequisiteData("2nde.algo.fonctions", "2nde.algo.boucles"),

        // Maths 1ère
        new PrerequisiteData("1ere.exp.etude", "1ere.exp.definition"),
        new PrerequisiteData("1ere.exp.etude", "1ere.derivation.variations"),
        new PrerequisiteData("1ere.exp.modeles", "1ere.exp.etude"),
        new PrerequisiteData("1ere.exp.modeles", "1ere.suites.geometriques"),
        new PrerequisiteData("1ere.probas.conditionnelle", "2nde.probas.tableaux"),
        new PrerequisiteData("1ere.probas.totales", "1ere.probas.conditionnelle"),
        new PrerequisiteData("1ere.probas.independance", "1ere.probas.conditionnelle"),
        new PrerequisiteData("1ere.va.loi", "2nde.probas.modele"),
        new PrerequisiteData("1ere.va.esperance", "1ere.va.loi"),

        // Maths Terminale
        new PrerequisiteData("tle.suites.recurrence", "1ere.suites.arithmetiques"),
        new PrerequisiteData("tle.suites.limites", "1ere.suites.geometriques"),
        new PrerequisiteData("tle.suites.monotones", "tle.suites.limites"),
        new PrerequisiteData("tle.limites.fonctions", "tle.suites.limites"),
        new PrerequisiteData("tle.ln.fonction", "1ere.exp.etude"),
        new PrerequisiteData("tle.convexite.composee", "1ere.derivation.usuelles"),
        new PrerequisiteData("tle.convexite.seconde", "tle.convexite.composee"),
        new PrerequisiteData("tle.convexite.inflexion", "tle.convexite.seconde"),
        new PrerequisiteData("tle.trigo.fonctions", "1ere.trigo.cos-sin"),
        new PrerequisiteData("tle.trigo.etude", "tle.trigo.fonctions"),
        new PrerequisiteData("tle.trigo.etude", "tle.convexite.composee"),
        new PrerequisiteData("tle.espace.vecteurs", "2nde.vecteurs.colinearite"),
        new PrerequisiteData("tle.espace.parametrique", "tle.espace.vecteurs"),
        new PrerequisiteData("tle.espace.orthogonalite", "1ere.produit-scalaire.coordonnees"),
        new PrerequisiteData("tle.espace.orthogonalite", "tle.espace.vecteurs"),
        new PrerequisiteData("tle.espace.plan", "tle.espace.orthogonalite"),
        new PrerequisiteData("tle.denombrement.combinaisons", "tle.denombrement.uplets"),
        new PrerequisiteData("tle.binomiale.bernoulli", "1ere.va.loi"),
        new PrerequisiteData("tle.binomiale.loi", "tle.binomiale.bernoulli"),
        new PrerequisiteData("tle.binomiale.loi", "tle.denombrement.combinaisons"),
        new PrerequisiteData("tle.binomiale.sommes", "1ere.va.esperance"),
        new PrerequisiteData("tle.binomiale.grands-nombres", "tle.binomiale.sommes"),
        new PrerequisiteData("tle.equadiff.ay", "1ere.exp.etude"),
        new PrerequisiteData("tle.equadiff.ayb", "tle.equadiff.ay"),
        new PrerequisiteData("tle.integrales.primitives", "1ere.derivation.usuelles"),
        new PrerequisiteData("tle.arith.pgcd", "tle.arith.congruences"),
        new PrerequisiteData("tle.arith.premiers", "tle.arith.pgcd"),
        new PrerequisiteData("tle.matrices.graphes", "tle.matrices.calcul"),
        new PrerequisiteData("tle.matrices.markov", "tle.matrices.graphes"),
        new PrerequisiteData("tle.matrices.markov", "1ere.probas.conditionnelle"),

        // Physique-chimie
        new PrerequisiteData("pc.3e.electrique.puissance", "pc.3e.electrique.ohm"),
        new PrerequisiteData("pc.3e.electrique.ohm", "pc.4e.electricite.tension"),
        new PrerequisiteData("pc.3e.cinetique.energie", "pc.4e.mouvement.vitesse"),
        new PrerequisiteData("pc.3e.atomes.ions", "pc.3e.atomes.structure"),
        new PrerequisiteData("pc.2nde.microscopique.mole", "pc.2nde.microscopique.atome"),
        new PrerequisiteData("pc.1ere.suivi.avancement", "pc.1ere.suivi.quantite"),
        new PrerequisiteData("pc.1ere.suivi.quantite", "pc.2nde.microscopique.mole"),
        new PrerequisiteData("pc.1ere.interactions.newton", "pc.2nde.mouvement.inertie"),
        new PrerequisiteData("pc.tle.newton.loi", "pc.tle.newton.cinematique"),
        new PrerequisiteData("pc.tle.newton.champs", "pc.tle.newton.loi"),
        new PrerequisiteData("pc.tle.acide-base.titrage", "pc.tle.acide-base.ph"),
        new PrerequisiteData("pc.tle.equilibre.piles", "pc.1ere.suivi.oxydoreduction"),

        // SVT
        new PrerequisiteData("svt.2nde.cellule.adn", "svt.3e.genetique.adn"),
        new PrerequisiteData("svt.1ere.genetique.expression", "svt.2nde.cellule.adn"),
        new PrerequisiteData("svt.1ere.genetique.mutations", "svt.1ere.genetique.divisions"),
        new PrerequisiteData("svt.tle.evolution.brassage", "svt.1ere.genetique.divisions"),
        new PrerequisiteData("svt.1ere.immunite.adaptative", "svt.1ere.immunite.innee"),
        new PrerequisiteData("svt.1ere.terre.lithosphere", "svt.4e.terre.tectonique"),
    };
}

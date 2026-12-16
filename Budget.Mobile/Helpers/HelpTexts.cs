namespace Budget.Mobile.Helpers;

/// <summary>
/// Textes d'aide contextuelle centralisés (infobulles Windows + pop-ups Android/Windows).
/// </summary>
public static class HelpTexts
{
    public const string DashboardGuide =
        "Le Tableau de bord résume vos finances du mois sélectionné :\n\n" +
        "• Utilisez < et > pour changer de mois (et « Aujourd'hui » pour revenir au mois courant).\n" +
        "• Les boutons « Importer PDF » et « + Ajouter » permettent d'enregistrer rapidement vos mouvements.\n" +
        "• Le Prévisionnel estime votre total de dépenses de fin de mois (charges fixes + rythme variable).\n" +
        "• Les blocs « Catégories à surveiller » et « Dérives en hausse » signalent automatiquement vos dépassements (≥ 80 % / 100 %) et les postes qui augmentent.\n" +
        "• Touchez n'importe quelle alerte ou dérive pour ouvrir directement l'histogramme sur 12 mois de cette catégorie.";

    public const string DashboardSolde =
        "Solde du mois = Entrées − Sorties du mois sélectionné.\n\n" +
        "Les transactions marquées comme « fantômes » (👻) sont automatiquement exclues de ces totaux pour refléter votre train de vie habituel.";

    public const string AddTransactionGuide =
        "Ajoutez ici une dépense ou un revenu :\n\n" +
        "• Commencez à taper une description : l'app vous propose des suggestions basées sur votre historique et pré-remplit la catégorie.\n" +
        "• Sur PC (Desktop) : chaque saisie est ajoutée au « Lot en attente » à droite, puis envoyée en base quand vous cliquez sur « Tout valider vers la BDD ».\n" +
        "• Sur téléphone : le bouton enregistre immédiatement la transaction.\n" +
        "• Pour un relevé bancaire complet, utilisez « Importer un relevé bancaire PDF ».";

    public const string GhostTransaction =
        "Une transaction fantôme (👻) existe dans votre historique, mais elle est exclue de vos statistiques, moyennes, budgets, calendrier et tableau de bord.\n\n" +
        "Exemple : une vente exceptionnelle, un remboursement ponctuel ou une avance qui fausserait votre budget mensuel.\n\n" +
        "Note : les transactions fantômes restent bien comptabilisées dans vos Projets.";

    public const string AddBatchLot =
        "Le mode lot (Desktop) vous permet d'enchaîner plusieurs saisies rapidement au clavier (touche Entrée), de vérifier les totaux Entrées/Sorties du lot, puis d'enregistrer toutes les lignes d'un seul coup.";

    public const string HistoryGuide =
        "Retrouvez et gérez toutes vos transactions :\n\n" +
        "• Recherchez par description/catégorie, filtrez par période rapide (Ce mois, 3 mois, Cette année, Tout) ou cochez/décochez Revenus, Dépenses et Fantômes.\n" +
        "• La barre de totaux se recalcule en direct selon vos filtres.\n" +
        "• Cliquez « 📊 CSV » pour exporter exactement les transactions affichées dans un fichier compatible Excel (UTF-8).\n" +
        "• Sur chaque ligne : ✏️ modifier, ✂️ fractionner, 👻 basculer fantôme/normale, 🗑️ supprimer (ou glissez vers la gauche sur téléphone).";

    public const string BudgetGuide =
        "Suivez vos dépenses par rapport aux plafonds mensuels fixés :\n\n" +
        "• Report mensuel symétrique (Jan → Déc) : si vous dépensez moins qu'un plafond, le reste s'ajoute au mois suivant. Si vous dépassez, le dépassement est déduit du mois suivant.\n" +
        "• Touchez une catégorie (ou le bouton 📊) pour ouvrir directement son histogramme sur 12 mois.\n" +
        "• Cliquez « Définir le Budget » pour ajuster vos plafonds à partir d'un mois donné.";

    public const string BudgetDisponible =
        "Disponible (avec report) = somme des plafonds mensuels de janvier jusqu'au mois en cours, moins vos dépenses des mois précédents.\n\n" +
        "Reste global cumulé = Disponible − Dépensé ce mois. Positif (vert) = vous êtes dans les clous ; négatif (rouge) = dépassement cumulé sur l'année.";

    public const string EditBudgetGuide =
        "Définissez ici vos plafonds mensuels par catégorie :\n\n" +
        "• Choisissez d'abord le mois d'effet avec < et > : les modifications s'appliquent à partir de ce mois-là et pour les mois suivants, SANS altérer vos anciens mois.\n" +
        "• Exemple : passez Voiture à 0 à partir de janvier prochain, ou augmentez Loyer à partir de juillet.\n" +
        "• Activez « Aide (Moyenne/mois) » pour voir votre vraie dépense moyenne par catégorie.";

    public const string EditBudgetDateEffet =
        "Historique des budgets datés :\n\n" +
        "Chaque changement est enregistré avec son mois d'effet. Les mois antérieurs conservent automatiquement leur ancien plafond dans le suivi et dans les graphiques Statistiques.";

    public const string RecurrencesGuide =
        "Gérez vos charges fixes, loyers, paies et abonnements :\n\n" +
        "1. Cliquez sur « + Nouvelle récurrence » pour déclarer une opération (Mensuelle, Aux 2 semaines ou Annuelle).\n" +
        "2. Chaque mois, l'app calcule automatiquement les échéances attendues (y compris les mois à 3 paies).\n" +
        "3. Si une opération existe déjà dans votre historique ou a été importée via PDF, elle passe automatiquement en « ✅ Enregistrée » (anti-doublon).\n" +
        "4. Cliquez « Valider » ou « ✓ Tout valider » pour ajouter les échéances restantes à votre historique en 1 clic.";

    public const string RecurrencesLissees =
        "Charges lissées / mois : convertit toutes vos charges fixes actives en coût mensuel équivalent :\n\n" +
        "• Mensuelle = montant × 1\n" +
        "• Aux 2 semaines = montant × 26 ÷ 12\n" +
        "• Annuelle (ex. assurance) = montant ÷ 12\n\n" +
        "Idéal pour connaître votre vrai coût fixe mensuel moyen.";

    public const string RecurrencesResteAVivre =
        "Reste à vivre fixe = Revenus fixes du mois − Charges fixes du mois (hors fantômes).\n\n" +
        "C'est le montant théoriquement disponible ce mois-ci pour vos dépenses variables (épicerie, sorties…) et votre épargne.";

    public const string StatsGuide =
        "Analysez vos finances sur 12 mois et repérez vos dérives :\n\n" +
        "• Vue Globale : compare vos Revenus (vert) et Dépenses (rouge) chaque mois, avec vos moyennes mensuelles et votre budget global en escalier.\n" +
        "• Par Catégorie : affiche vos dépenses mensuelles sur une catégorie, la ligne du budget fixé (qui suit vos changements datés), la moyenne et un tableau chiffré pliable.\n" +
        "• Dérives 📈 : compare un mois donné au mois précédent et à votre moyenne des 6 derniers mois pour identifier immédiatement les catégories qui augmentent ou dépassent plusieurs mois de suite.\n" +
        "• Sur téléphone : glissez horizontalement sur le graphique pour parcourir les 12 mois.";

    public const string CalendarGuide =
        "Le Bilan annuel résume vos Entrées, Sorties et Économies mois par mois sur l'année sélectionnée (hors transactions fantômes).\n\n" +
        "Astuce : touchez n'importe quel mois pour ouvrir directement l'Historique filtré sur ce mois précis.";

    public const string ImportPdfGuide =
        "Importez vos relevés bancaires Desjardins (Mastercard/Visa ou compte bancaire) :\n\n" +
        "• Chaque ligne est cochée par défaut et sa description est modifiable.\n" +
        "• L'app déduit la catégorie d'après votre historique ; les lignes sans catégorie sont encadrées en orange.\n" +
        "• Les lignes surlignées en jaune signalent un doublon potentiel (même montant à ±3 jours) : cliquez « Décocher doublons » pour les écarter en 1 clic.\n" +
        "• Règles d'exclusion 🚫 : les lignes correspondant à vos mots-clés (ex. PAIEMENT CAISSE, virements) sont automatiquement décochées à l'ouverture.\n" +
        "• Utilisez ✂️ pour fractionner une facture en plusieurs catégories, ou 🚫 sur une ligne pour l'ignorer automatiquement lors des prochains relevés.";

    public const string ProjetsGuide =
        "Les Projets vous permettent de suivre le bilan financier dédié d'un événement précis (ex. Chalet, Voyage, Rénovations).\n\n" +
        "• Associez des catégories d'Entrées (remboursements, contributions) et de Sorties (dépenses du projet).\n" +
        "• Toutes les transactions de ces catégories — y compris les transactions fantômes (👻) — sont regroupées automatiquement.\n" +
        "• Touchez une carte pour voir le détail, modifier les catégories ou supprimer le projet.";

    public const string CreateProjetGuide =
        "Configurez les catégories suivies par votre projet :\n\n" +
        "• Entrées (+) : catégories comptées en positif dans le bilan du projet.\n" +
        "• Sorties (-) : catégories comptées en négatif.\n" +
        "• Une même catégorie ne peut pas être sélectionnée à la fois en entrée et en sortie.\n" +
        "• Utilisez la barre de recherche pour filtrer rapidement les catégories.";

    public const string ProjetDetailGuide =
        "Bilan cumulé de toutes les transactions liées aux catégories de ce projet (transactions fantômes incluses).\n\n" +
        "• « Modifier » permet de renommer le projet ou d'ajuster ses catégories.\n" +
        "• « Supprimer » retire uniquement le projet : vos transactions dans l'Historique sont conservées.";

    public const string ApiKeyGuide =
        "Votre API Cloud Run est protégée par une clé secrète (en-tête X-Api-Key).\n\n" +
        "• Collez votre clé API une seule fois puis cliquez « Vérifier et enregistrer ».\n" +
        "• Elle est vérifiée auprès du serveur puis stockée de manière chiffrée sur cet appareil.\n" +
        "• Vous pouvez la mettre à jour ou l'effacer ici à tout moment.";

    public const string CategoriesGuide =
        "Gérez librement vos catégories sans avoir à modifier ou redéployer l'application :\n\n" +
        "• Créez de nouvelles catégories (ex. Voyage Japon 2027, Travaux…).\n" +
        "• Renommez n'importe quelle catégorie : le nouveau nom se met à jour partout.\n" +
        "• Archivez une ancienne catégorie (ex. Voiture vendue) : elle disparaît des listes de saisie mais reste lisible dans tout votre historique, vos stats et vos projets.\n" +
        "• Vous pouvez restaurer une catégorie archivée à tout moment.";

    public const string SplitGuide =
        "Le fractionnement (✂️ Split) découpe un paiement unique en plusieurs catégories (ex. facture Costco de 200 $ = 120 $ Alimentation + 50 $ Chats + 30 $ Maison).\n\n" +
        "• Ajoutez autant de parts que nécessaire.\n" +
        "• Le bouton de validation s'active dès que le « Reste à répartir » atteint 0,00 $.\n" +
        "• Dans l'Historique, l'opération est atomique côté serveur (aucun risque de perte).";

    public const string DashboardForecastGuide =
        "Le prévisionnel estime votre total de dépenses à la fin du mois sans se laisser piéger par vos charges fixes tombées en début de mois :\n\n" +
        "• Charges fixes déjà enregistrées + charges fixes récurrentes restantes du mois (Lot F1).\n" +
        "• Dépenses variables : extrapolées au rythme actuel jusqu'à la fin du mois (avec un lissage les 2 premiers jours).\n" +
        "• Comparez votre projection au budget global du mois (hors transactions fantômes).";

    public const string DashboardAlertsGuide =
        "Remonte automatiquement les catégories ayant consommé au moins 80 % (orange) ou dépassé 100 % (rouge) de leur budget disponible (report symétrique Jan → mois inclus).\n\n" +
        "Touchez une ligne pour ouvrir son histogramme sur 12 mois dans Statistiques.";

    public const string DriftsGuide =
        "Le détecteur de dérives compare vos dépenses du mois choisi à :\n\n" +
        "• Votre mois précédent (variation à court terme).\n" +
        "• Votre moyenne mensuelle sur les 6 derniers mois (tendance de fond).\n" +
        "• Votre plafond budgétaire (repère les catégories en dépassement 2 mois consécutifs ou plus).\n\n" +
        "Touchez une catégorie pour ouvrir immédiatement son histogramme détaillé.";

    public const string PdfExclusionRulesGuide =
        "Définissez des mots-clés à ignorer automatiquement lors de l'import de vos relevés PDF (ex. « PAIEMENT CAISSE », « VIREMENT », nom d'un proche).\n\n" +
        "• La détection ignore les majuscules et les accents.\n" +
        "• Les lignes correspondantes sont décochées automatiquement dès l'ouverture du PDF (vous pouvez toujours en recocher une manuellement si besoin).\n" +
        "• Vos règles sont synchronisées sur le serveur : elles fonctionnent sur Windows comme sur Android.";
}

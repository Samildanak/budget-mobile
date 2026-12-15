using Budget.Mobile.Models;

namespace Budget.Mobile.Helpers;

public static class CategoryHelper
{
    private static readonly object SyncLock = new();
    private static Dictionary<int, CategorieItem> _cache = BuildDefaultDictionary();

    public static event EventHandler? CategoriesChanged;

    private static Dictionary<int, CategorieItem> BuildDefaultDictionary()
    {
        var defaults = new Dictionary<int, CategorieItem>();
        foreach (TypeCategorie cat in Enum.GetValues(typeof(TypeCategorie)))
        {
            int id = (int)cat;
            defaults[id] = new CategorieItem
            {
                Id = id,
                Nom = GetDefaultNom(cat),
                EstArchivee = false,
                Ordre = id
            };
        }
        return defaults;
    }

    public static void ResetToDefaults()
    {
        lock (SyncLock)
        {
            _cache = BuildDefaultDictionary();
        }
        CategoriesChanged?.Invoke(null, EventArgs.Empty);
    }

    public static void UpdateFromServer(IEnumerable<CategorieItem> serverCategories)
    {
        var list = serverCategories?.ToList();
        if (list == null || list.Count == 0)
            return;

        lock (SyncLock)
        {
            var next = BuildDefaultDictionary();
            foreach (var item in list)
            {
                if (string.IsNullOrWhiteSpace(item.Nom))
                    continue;

                next[item.Id] = new CategorieItem
                {
                    Id = item.Id,
                    Nom = item.Nom.Trim(),
                    EstArchivee = item.EstArchivee,
                    Ordre = item.Ordre
                };
            }
            _cache = next;
        }

        CategoriesChanged?.Invoke(null, EventArgs.Empty);
    }

    public static string GetNomAffichage(TypeCategorie cat)
    {
        int id = (int)cat;
        lock (SyncLock)
        {
            if (_cache.TryGetValue(id, out var item) && !string.IsNullOrWhiteSpace(item.Nom))
                return item.Nom;
        }

        return Enum.IsDefined(typeof(TypeCategorie), cat)
            ? GetDefaultNom(cat)
            : $"Catégorie #{id}";
    }

    public static bool IsArchived(TypeCategorie cat)
    {
        int id = (int)cat;
        lock (SyncLock)
        {
            return _cache.TryGetValue(id, out var item) && item.EstArchivee;
        }
    }

    public static IReadOnlyList<CategorieItem> GetAllItems(bool includeArchived = true)
    {
        lock (SyncLock)
        {
            return _cache.Values
                .Where(c => includeArchived || !c.EstArchivee)
                .OrderBy(c => c.EstArchivee)
                .ThenBy(c => c.Nom, StringComparer.CurrentCultureIgnoreCase)
                .Select(c => new CategorieItem
                {
                    Id = c.Id,
                    Nom = c.Nom,
                    EstArchivee = c.EstArchivee,
                    Ordre = c.Ordre
                })
                .ToList();
        }
    }

    public static IReadOnlyList<TypeCategorie> GetActiveCategories()
    {
        return GetAllItems(includeArchived: false)
            .Select(c => (TypeCategorie)c.Id)
            .ToList();
    }

    public static IReadOnlyList<TypeCategorie> GetAllCategories()
    {
        return GetAllItems(includeArchived: true)
            .Select(c => (TypeCategorie)c.Id)
            .ToList();
    }

    private static string GetDefaultNom(TypeCategorie cat) => cat switch
    {
        TypeCategorie.Alimentation => "Alimentation",
        TypeCategorie.Loyer => "Loyer & Charges",
        TypeCategorie.Transport => "Transport",
        TypeCategorie.JeuxVideo => "Jeux Vidéo",
        TypeCategorie.Restaurant => "Restaurant",
        TypeCategorie.Salaire => "Salaire / Revenus",
        TypeCategorie.Epargne => "Épargne",
        TypeCategorie.Autres => "Divers",
        TypeCategorie.RemboursementPrinceEdouard2026 => "Remboursement Prince Edouard 2026",
        TypeCategorie.AbonnementTV => "Abonnement TV",
        TypeCategorie.AbonnementMusique => "Abonnement Musique",
        TypeCategorie.AbonnementJeux => "Abonnement Jeux",
        TypeCategorie.Beaute => "Beauté",
        TypeCategorie.TelephoneInternet => "Téléphone/Internet",
        TypeCategorie.DepensesPrinceEdouard2026 => "Dépense Prince Edouard 2026",
        TypeCategorie.Electricite => "Électricité",
        TypeCategorie.DepenseChalet => "Dépense Chalet",
        TypeCategorie.RemboursementChalet => "Remboursement Chalet",
        _ => cat.ToString()
    };
}

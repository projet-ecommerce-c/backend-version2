# Ecommerce.Api

**Backend e-commerce en ASP.NET Core (.NET 11) avec moteur de recherche sémantique propulsé par Ollama et pgvector.**

![.NET](https://img.shields.io/badge/.NET-11.0-512BD4?logo=dotnet&logoColor=white)
![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-Web%20API-512BD4?logo=dotnet&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-pgvector-4169E1?logo=postgresql&logoColor=white)
![EF Core](https://img.shields.io/badge/EF%20Core-Npgsql-512BD4)
![Ollama](https://img.shields.io/badge/Ollama-bge--m3%20%2B%20qwen3%3A4b-black)
![Statut](https://img.shields.io/badge/statut-projet%20p%C3%A9dagogique-orange)

> Projet pédagogique : API REST complète (espace **Admin**, espace **Client**) enrichie d'un
> **moteur de recherche en langage naturel**. La recherche ne fait pas appel à un LLM pour
> répondre : elle transforme produits et requêtes en **vecteurs** (embeddings), puis classe les
> résultats par **similarité cosinus** directement dans PostgreSQL grâce à **pgvector**.

---

## Sommaire

- [Fonctionnalités](#fonctionnalités)
- [Architecture](#architecture)
- [Stack technique](#stack-technique)
- [Structure du projet](#structure-du-projet)
- [Démarrage rapide](#démarrage-rapide)
- [Configuration](#configuration)
- [API REST](#api-rest)
- [Moteur de recherche IA](#moteur-de-recherche-ia)
  - [Principe](#principe)
  - [Deux modèles, deux rôles](#deux-modèles-deux-rôles)
  - [Pipeline de recherche](#pipeline-de-recherche)
  - [Indexation des vecteurs](#indexation-des-vecteurs)
  - [Analyse de la requête](#analyse-de-la-requête)
  - [Détection de catégorie](#détection-de-catégorie)
  - [Recherche vectorielle](#recherche-vectorielle)
  - [Format de réponse](#format-de-réponse)
  - [Schéma de données vectoriel](#schéma-de-données-vectoriel)
  - [Endpoints IA](#endpoints-ia)
  - [Requêtes de test](#requêtes-de-test)
  - [Limites et pistes d'amélioration](#limites-et-pistes-damélioration)
- [Sécurité et points d'attention](#sécurité-et-points-dattention)
- [Roadmap](#roadmap)

---

## Fonctionnalités

### Espace administrateur

- Authentification JWT (rôle `Admin`).
- CRUD **produits** avec upload d'image (`wwwroot/images`, 5 Mo max).
- CRUD **catégories** (nom unique).
- Gestion des **clients** : consultation, activation / désactivation.
- Gestion des **commandes** : confirmation, préparation, clôture, annulation.
- **Dashboard** : chiffre d'affaires, ventes par période, top produits, alertes de stock.
- **Réindexation IA** automatique après création / modification d'un produit ou d'une catégorie.

### Espace client

- Inscription / connexion (JWT, rôle `Client`) et gestion du profil.
- Catalogue public filtrable (recherche, catégorie, prix, disponibilité, tri, pagination).
- Gestion des **adresses** de livraison.
- **Panier** persistant, validé avant commande.
- Passage de commande transactionnel avec **décrémentation atomique du stock**.
- Suivi de commande, annulation et remboursement simulé.

### Moteur de recherche IA

- Recherche en **langage naturel** (français, tolérante aux fautes et au multilingue).
- Extraction automatique de filtres : **prix min / max**, **disponibilité**, **intention d'achat**.
- Classement par similarité sémantique (embeddings `bge-m3`, 1024 dimensions).
- Résultats structurés et explicables (requête nettoyée, filtres appliqués, catégorie devinée).

---

## Architecture

```mermaid
flowchart LR
    Front[Frontend React] -->|HTTP JSON| MW

    subgraph API[Ecommerce.Api - ASP.NET Core]
        MW[Middlewares<br/>ExceptionHandler, CORS,<br/>Authentication, Authorization]
        Ctrl[Controllers<br/>Admin / EspaceClient / AI]
        Svc[Services<br/>JWT, Claims, ClientActif]
        AI[Services/AI<br/>Embeddings, Analyzer,<br/>Matcher, Semantic Search]
        DbCtx[AppDbContext<br/>EF Core]
        MW --> Ctrl
        Ctrl --> Svc
        Ctrl --> DbCtx
        Ctrl --> AI
        Svc --> DbCtx
        AI --> DbCtx
    end

    DbCtx -->|Npgsql| PG[(PostgreSQL<br/>+ pgvector)]
    AI -->|HTTP /api/embed /api/chat| Ollama[Ollama local<br/>bge-m3 + qwen3:4b]
    API -->|UseStaticFiles| Images[wwwroot/images]
```

Le projet suit une architecture en couches :

| Couche | Dossier | Rôle |
|---|---|---|
| Présentation | `Controllers/` | Routes HTTP, validation, codes de retour |
| Contrats | `Dtos/` | Objets d'entrée (validation) et de sortie (records) |
| Domaine | `Models/` | Entités EF Core, enums, entités vectorielles |
| Accès données | `Data/` | `AppDbContext`, mapping snake_case, seed admin |
| Logique transverse | `Services/` | JWT, claims, filtre client actif, références |
| Intelligence | `Services/AI/` | Embeddings, analyse de requête, similarité, recherche |

---

## Stack technique

| Composant | Version / choix |
|---|---|
| Framework | .NET **11** (`net11.0`), ASP.NET Core Web API |
| ORM | EF Core 11 + `Npgsql.EntityFrameworkCore.PostgreSQL` |
| Base de données | PostgreSQL + extension **pgvector** |
| Vecteurs | `Pgvector` 0.3.2, `Pgvector.EntityFrameworkCore` 0.3.0 |
| Authentification | JWT Bearer + **BCrypt.Net-Next** |
| IA | **Ollama** : `bge-m3` (embeddings) et `qwen3:4b` (chat) |
| Documentation | OpenAPI + **Scalar** |
| Conventions SQL | `UseSnakeCaseNamingConvention()` (tables/colonnes en `snake_case`) |

---

## Structure du projet

```text
Ecommerce.Api/
├─ Controllers/
│  ├─ Admin/                     # Auth, Produits, Catégories, Clients, Commandes, Dashboard
│  ├─ EspaceClient/              # ClientAuth, Catalogue, Adresses, Panier, CommandesClient
│  ├─ EmbeddingController.cs     # POST /api/embeddings/products/index
│  ├─ CategoryEmbeddingController.cs
│  └─ ProductSemanticSearchController.cs
├─ Data/
│  ├─ AppDbContext.cs            # Mapping EF Core (TPT, relations, vector(1024))
│  └─ DbSeeder.cs                # Création de l'admin initial
├─ Dtos/                         # Contrats d'API
├─ Models/
│  ├─ Entities.cs                # Utilisateur, Client, Produit, Commande, Paiement...
│  ├─ Enums.cs                   # StatutCommande, ModePaiement, StatutPaiement
│  ├─ ProduitEmbedding.cs        # Vecteur produit
│  └─ CategorieEmbedding.cs      # Vecteur catégorie
├─ Services/
│  ├─ JwtService.cs
│  ├─ ClaimsExtensions.cs
│  ├─ ClientActifAttribute.cs
│  ├─ ReferenceGenerator.cs
│  └─ AI/
│     ├─ OllamaClient.cs
│     ├─ ProductEmbeddingService.cs
│     ├─ CategoryEmbeddingService.cs
│     ├─ ProductSearchQueryAnalyzer.cs
│     ├─ ProductCategoryMatcher.cs
│     ├─ ProductSemanticSearchService.cs
│     └─ OllamaTestController.cs # Endpoints de test Ollama
├─ wwwroot/images/               # Images produits servies en statique
├─ Program.cs                    # Configuration, DI, JWT, CORS, pipeline HTTP
├─ appsettings.json
├─ appsettings.Development.json  # Config IA (ignoré par Git)
├─ Ecommerce.Api.csproj
└─ global.json
```

---

## Démarrage rapide

### Prérequis

| Outil | Version / remarque |
|---|---|
| [.NET SDK](https://dotnet.microsoft.com/) | **11.0.100+** (voir `global.json`) |
| [PostgreSQL](https://www.postgresql.org/) | 16+ recommandé, avec l'extension **pgvector** |
| [Ollama](https://ollama.com/) | en local, sur `http://localhost:11434` |
| Modèles Ollama | `bge-m3` et `qwen3:4b` |

```bash
ollama pull bge-m3
ollama pull qwen3:4b
ollama serve
```

> Sans Ollama, tout le CRUD fonctionne ; seules l'indexation et la recherche IA échouent.

### 1. Restaurer les dépendances

```bash
dotnet restore
```

### 2. Préparer la base de données

> ⚠️ **Le dépôt ne contient ni migrations EF ni script SQL complet.**
> Le schéma doit être créé manuellement à partir des entités de `Data/AppDbContext.cs`.
> Un script versionné est prévu dans la [roadmap](#roadmap).

```bash
createdb ecommerce
psql -d ecommerce -c "CREATE EXTENSION IF NOT EXISTS vector;"
```

Les tables applicatives (`utilisateurs`, `clients`, `administrateurs`, `adresses`,
`categories`, `produits`, `commandes`, `lignes_commande`, `paiements`) doivent exister avant
le premier lancement. Les deux tables vectorielles nécessaires à l'IA peuvent être créées avec :

```sql
-- Table des embeddings produits
CREATE TABLE IF NOT EXISTS produit_emb (
    id           BIGINT GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    produit_id   INTEGER NOT NULL UNIQUE REFERENCES produits(id) ON DELETE CASCADE,
    embedding    vector(1024) NOT NULL,
    model_name   VARCHAR(100) NOT NULL DEFAULT 'bge-m3',
    source_hash  VARCHAR(64),
    indexed_at   TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- Table des embeddings catégories
CREATE TABLE IF NOT EXISTS categorie_emb (
    id           BIGINT GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    categorie_id INTEGER NOT NULL UNIQUE REFERENCES categories(id) ON DELETE CASCADE,
    embedding    vector(1024) NOT NULL,
    model_name   VARCHAR(100) NOT NULL DEFAULT 'bge-m3',
    source_hash  VARCHAR(64),
    indexed_at   TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- Optionnel mais recommandé : index approximatif pour la similarité cosinus
CREATE INDEX IF NOT EXISTS ix_produit_emb_embedding
    ON produit_emb USING hnsw (embedding vector_cosine_ops);
CREATE INDEX IF NOT EXISTS ix_categorie_emb_embedding
    ON categorie_emb USING hnsw (embedding vector_cosine_ops);
```

### 3. Configurer les secrets

Les valeurs sensibles ne sont **jamais** dans le dépôt. Le projet utilise les
[user-secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) avec l'identifiant
`3d0f2542-8d62-4fe4-a73b-849d712d499a` (déjà présent dans le `.csproj`).

```bash
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=ecommerce;Username=postgres;Password=VOTRE_MOT_DE_PASSE"
dotnet user-secrets set "Jwt:Key" "une-cle-aleatoire-de-32-caracteres-minimum"
dotnet user-secrets set "SeedAdmin:Email" "admin@example.com"
dotnet user-secrets set "SeedAdmin:Password" "UnMotDePasseFort!2026"
# Facultatif
dotnet user-secrets set "SeedAdmin:Nom" "Admin"
dotnet user-secrets set "SeedAdmin:Prenom" "Principal"
```

L'administrateur initial est créé automatiquement au démarrage **si aucun admin n'existe**
(`DbSeeder`) et si `SeedAdmin:Email` / `SeedAdmin:Password` sont fournis.

### 4. Configurer Ollama (facultatif)

`appsettings.Development.json` est ignoré par Git. Si le fichier est absent, les valeurs par
défaut du code s'appliquent (`http://localhost:11434`, `bge-m3`, `qwen3:4b`, timeout 120 s).
Pour personnaliser :

```json
{
  "AI": {
    "Ollama": {
      "BaseUrl": "http://localhost:11434",
      "ChatModel": "qwen3:4b",
      "EmbeddingModel": "bge-m3",
      "TimeoutSeconds": 300
    }
  }
}
```

### 5. Lancer l'API

```bash
dotnet run --launch-profile http
```

| URL | Description |
|---|---|
| `http://localhost:5186` | API |
| `http://localhost:5186/openapi/v1.json` | Document OpenAPI |
| `http://localhost:5186/scalar` | Interface de test Scalar (Development) |

### 6. Indexer puis rechercher

```bash
# 1) Indexer les catégories (obligatoire pour la détection de catégorie)
curl -X POST http://localhost:5186/api/embeddings/categories/index

# 2) Indexer les produits (obligatoire pour la recherche)
curl -X POST http://localhost:5186/api/embeddings/products/index

# 3) Rechercher
curl -X POST http://localhost:5186/api/products/semantic-search \
  -H "Content-Type: application/json" \
  -d '{"query":"souris sans fil pas chère entre 50 et 150 dt en stock"}'
```

Sous PowerShell :

```powershell
Invoke-RestMethod -Method Post `
  -Uri http://localhost:5186/api/products/semantic-search `
  -ContentType "application/json" `
  -Body '{"query":"souris sans fil pas chère entre 50 et 150 dt en stock"}'
```

---

## Configuration

| Clé | Obligatoire | Valeur par défaut | Description |
|---|---|---|---|
| `ConnectionStrings:Default` | ✅ | — | Chaîne de connexion PostgreSQL |
| `Jwt:Key` | ✅ | — | Clé HMAC de signature (32+ caractères) |
| `Jwt:Issuer` | ❌ | `EcommerceApi` | Émetteur du token |
| `Jwt:Audience` | ❌ | `EcommerceClient` | Audience du token |
| `Jwt:ExpireHours` | ❌ | `8` | Durée de vie du token |
| `Cors:Origins` | ❌ | `http://localhost:5173` | Origines autorisées (frontend) |
| `AI:Ollama:BaseUrl` | ❌ | `http://localhost:11434` | URL d'Ollama |
| `AI:Ollama:ChatModel` | ❌ | `qwen3:4b` | Modèle de chat |
| `AI:Ollama:EmbeddingModel` | ❌ | `bge-m3` | Modèle d'embeddings |
| `AI:Ollama:TimeoutSeconds` | ❌ | `120` (`300` en Development) | Timeout HTTP |
| `SeedAdmin:Email` | ❌ | — | Email de l'admin initial |
| `SeedAdmin:Password` | ❌ | — | Mot de passe de l'admin initial |

> Les secrets sont chargés dans `%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json`
> (Windows). `dotnet user-secrets list` affiche les clés configurées.

---

## API REST

Toutes les routes renvoient du JSON, les enums sont sérialisés en texte
(`JsonStringEnumConverter`). Les listes sont paginées avec `PagedResult<T>`
(`page`, `pageSize` borné entre 1 et 100).

### Authentification

| Méthode | Route | Accès |
|---|---|---|
| `POST` | `/api/auth/register` | Public (inscription client) |
| `POST` | `/api/auth/login` | Public |
| `GET` / `PUT` | `/api/auth/me` | Client |
| `PUT` | `/api/auth/me/mot-de-passe` | Client |
| `POST` | `/api/admin/auth/login` | Public |
| `POST` | `/api/admin/auth/register` | Public ⚠️ (voir [Sécurité](#sécurité-et-points-dattention)) |
| `GET` / `PUT` | `/api/admin/auth/me` | Admin |
| `PUT` | `/api/admin/auth/me/mot-de-passe` | Admin |

### Catalogue (public)

| Méthode | Route | Description |
|---|---|---|
| `GET` | `/api/catalogue/produits` | Liste filtrée : `search`, `categorieId`, `prixMin`, `prixMax`, `disponibleSeulement`, `sortBy` (`nom`/`prix`), `desc`, `page`, `pageSize` |
| `GET` | `/api/catalogue/produits/{id}` | Détail d'un produit |
| `GET` | `/api/catalogue/categories` | Catégories + nombre de produits |

### Panier et commandes client

| Méthode | Route | Description |
|---|---|---|
| `GET` | `/api/client/panier` | Panier courant (recalcul des prix) |
| `POST` | `/api/client/panier/lignes` | Ajouter un produit (quantités cumulées) |
| `PUT` | `/api/client/panier/lignes/{produitId}` | Modifier la quantité |
| `DELETE` | `/api/client/panier/lignes/{produitId}` | Retirer une ligne |
| `DELETE` | `/api/client/panier` | Vider le panier |
| `POST` | `/api/client/panier/valider` | Vérifier le panier avant commande |
| `POST` | `/api/client/commandes/confirmer` | Transformer le panier en commande |
| `GET` | `/api/client/commandes` | Mes commandes |
| `GET` | `/api/client/commandes/{id}` | Détail + suivi |
| `POST` | `/api/client/commandes/{id}/annuler` | Annuler (restock + remboursement simulé) |

> Le panier est modélisé comme une `Commande` au statut `EnAttente` **sans paiement**.
> La confirmation crée le paiement, fige les prix et décrémente le stock de façon atomique
> dans une transaction.

### Administration

| Méthode | Route | Description |
|---|---|---|
| `GET` / `POST` | `/api/admin/produits` | Liste / création |
| `GET` / `PUT` / `DELETE` | `/api/admin/produits/{id}` | Détail / modification / suppression |
| `POST` | `/api/admin/produits/{id}/image` | Upload d'image (`jpg`, `jpeg`, `png`, `webp`) |
| `GET` / `POST` | `/api/admin/categories` | Liste / création |
| `GET` / `PUT` / `DELETE` | `/api/admin/categories/{id}` | Détail / modification / suppression |
| `GET` | `/api/admin/clients` | Liste des clients |
| `GET` | `/api/admin/clients/{id}` | Détail + total dépensé |
| `PUT` | `/api/admin/clients/{id}/activer` | Activer un compte |
| `PUT` | `/api/admin/clients/{id}/desactiver` | Désactiver un compte |
| `GET` | `/api/admin/commandes` | Liste des commandes |
| `GET` | `/api/admin/commandes/{id}` | Détail |
| `POST` | `/api/admin/commandes/{id}/confirmer` | `EnAttente` → `Confirmee` |
| `POST` | `/api/admin/commandes/{id}/preparer` | `Confirmee` → `EnPreparation` |
| `POST` | `/api/admin/commandes/{id}/cloturer` | `EnPreparation` → `Livree` |
| `POST` | `/api/admin/commandes/{id}/annuler` | Annuler (restock) |
| `GET` | `/api/admin/dashboard` | Indicateurs globaux |
| `GET` | `/api/admin/dashboard/ventes` | Ventes par jour / mois |
| `GET` | `/api/admin/dashboard/top-produits` | Meilleures ventes |
| `GET` | `/api/admin/dashboard/stocks` | Ruptures et stocks faibles |

### IA

| Méthode | Route | Description |
|---|---|---|
| `POST` | `/api/products/semantic-search` | Recherche sémantique |
| `POST` | `/api/embeddings/products/index` | Réindexer tous les produits |
| `POST` | `/api/embeddings/categories/index` | Réindexer toutes les catégories |
| `POST` | `/api/ai/test/chat` | Tester le modèle de chat |
| `POST` | `/api/ai/test/embedding` | Tester la génération d'un vecteur |
| `GET` | `/api/test-db` | Test de connexion à la base ⚠️ public |

---

## Moteur de recherche IA

### Principe

La recherche repose sur des **embeddings** : un modèle transforme un texte en un vecteur de
**1024 nombres**. Deux textes proches sémantiquement produisent des vecteurs proches.
On mesure cette proximité avec la **distance cosinus**, calculée par PostgreSQL/pgvector.

```text
"clavier mécanique"  ──► bge-m3 ──► [0.12, -0.04, 0.87, ...]  (1024 dims)
"clavier gamer"      ──► bge-m3 ──► [0.11, -0.03, 0.85, ...]  ──► similarité élevée
"casque audio"       ──► bge-m3 ──► [-0.33, 0.51, 0.02, ...]  ──► similarité faible
```

> **Ce n'est pas un LLM qui répond.** Le LLM `qwen3:4b` n'intervient que dans l'endpoint de
> test `/api/ai/test/chat`. La recherche est 100 % vectorielle, donc rapide et déterministe.

### Deux modèles, deux rôles

| Modèle | Endpoint Ollama | Dimensions | Rôle |
|---|---|---|---|
| **`bge-m3`** | `/api/embed` | **1024** | Vectorisation des produits, catégories et requêtes |
| **`qwen3:4b`** | `/api/chat` | — | Assistant conversationnel (test / démonstration) |

`bge-m3` est **multilingue** : une requête en anglais fonctionne sur un catalogue en français.
La dimension **1024 est imposée** par le code (`OllamaClient.EmbedAsync`) et par la colonne
`vector(1024)`.

### Pipeline de recherche

```mermaid
sequenceDiagram
    autonumber
    participant C as Client
    participant API as SemanticSearchController
    participant S as ProductSemanticSearchService
    participant A as ProductSearchQueryAnalyzer
    participant M as ProductCategoryMatcher
    participant O as Ollama
    participant DB as PostgreSQL pgvector

    C->>API: POST /api/products/semantic-search
    API->>S: SearchAsync(query)
    S->>A: Analyze(query)
    A-->>S: SemanticQuery + filtres + intention
    S->>M: FindBestCategoryAsync(SemanticQuery)
    M->>O: /api/embed par mot-clé
    M->>DB: CosineDistance sur categorie_emb
    M-->>S: catégorie probable
    S->>O: /api/embed sur SemanticQuery
    O-->>S: vecteur 1024
    S->>DB: SELECT + filtres prix/stock + CosineDistance LIMIT 50
    DB-->>S: candidats
    S->>S: seuil 0.50 + tri + top 5
    S-->>API: résultat structuré
    API-->>C: JSON
```

Résumé des 12 étapes implémentées dans `ProductSemanticSearchService` :

1. Analyse de la requête (regex) ;
2. Détection de la catégorie la plus probable (informatif) ;
3. Génération de l'embedding de la requête nettoyée ;
4. Sélection des embeddings produits (`model_name = 'bge-m3'`) ;
5. Filtre prix minimum ;
6. Filtre prix maximum ;
7. Filtre disponibilité (`quantite_disponible > 0`) ;
8. Calcul `1 - CosineDistance`, tri décroissant, **top 50** ;
9. Seuil de pertinence : **similarité ≥ 0.50** ;
10. Projection des champs utiles ;
11. Tri selon l'intention de prix ;
12. **Top 5** et réponse JSON.

### Indexation des vecteurs

```mermaid
flowchart TD
    A[POST /api/embeddings/products/index] --> B[Charger les produits + catégories]
    B --> C[Construire le texte descriptif]
    C --> D[Calculer le SHA-256 du texte]
    D --> E{Hash identique<br/>et modèle bge-m3 ?}
    E -->|oui| F[Skip - aucun appel Ollama]
    E -->|non| G[POST /api/embed]
    G --> H[Vecteur float 1024]
    H --> I[Créer ou mettre à jour produit_emb]
    I --> J[SaveChanges]
```

**Texte vectorisé pour un produit** (construit dans `ProductEmbeddingService`) :

```text
Nom du produit : Souris sans fil Logitech M185
Description : Souris compacte, récepteur USB, autonomie 12 mois
Catégorie : Informatique
Description de la catégorie : Périphériques, ordinateurs et accessoires
```

Inclure la catégorie enrichit le contexte sémantique du produit.

**Optimisation par hash** : un SHA-256 du texte est stocké dans `source_hash`. Si le hash n'a
pas changé **et** que le modèle est `bge-m3`, l'embedding est ignoré (`skipped`). Sinon il est
recalculé et mis à jour.

| Service | Texte vectorisé | Sauvegarde |
|---|---|---|
| `ProductEmbeddingService` | nom + description + catégorie + description catégorie | `SaveChangesAsync` **à chaque produit** |
| `CategoryEmbeddingService` | nom + description | `SaveChangesAsync` **une seule fois** à la fin |

Réponse de l'indexation produits :

```json
{
  "success": true,
  "message": "Indexation des produits terminée.",
  "result": {
    "totalProduits": 24,
    "indexed": 3,
    "skipped": 21,
    "model": "bge-m3",
    "dimensions": 1024
  }
}
```

> L'indexation est aussi déclenchée automatiquement après un CRUD produit/catégorie
> (`ProduitsController`, `CategoriesController`). Elle réindexe **tout le catalogue** :
> voir [Limites](#limites-et-pistes-damélioration).

### Analyse de la requête

`ProductSearchQueryAnalyzer` extrait les contraintes **sans IA**, par expressions régulières.
C'est rapide, prévisible et explicable.

| Règle | Exemples reconnus | Effet |
|---|---|---|
| Intervalle | `entre 100 et 300`, `de 50 à 100` | `MinPrice` + `MaxPrice` |
| Prix maximum | `moins de 500`, `maximum 200`, `jusqu'à 300` | `MaxPrice` |
| Prix minimum | `à partir de 1500`, `au moins 200`, `plus de 100` | `MinPrice` |
| Disponibilité | `disponible`, `en stock`, `disponibilité` | `InStockOnly = true` |
| Intention « pas cher » | `pas cher`, `économique`, `abordable`, `petit budget` | `Cheapest` |
| Intention « qualité-prix » | `rapport qualité-prix`, `meilleur rapport qualité prix` | `BestValue` |
| Intention « budget » | `budget moyen`, `prix raisonnable`, `prix modéré` | `Budget` |

Une fois les filtres extraits, ces expressions sont **retirées** de la requête pour produire
le `SemanticQuery` réellement vectorisé. Exemple :

```text
Entrée   : "souris sans fil pas chère entre 50 et 150 dt en stock"
Nettoyée : "souris sans fil dt"
Filtres  : min=50, max=150, stock=true
Intention: Cheapest
```

Si le nettoyage vide complètement la requête, le texte d'origine est conservé en repli.

> ⚠️ **Détail réel du nettoyage** : dans un intervalle `entre X et Y dt`, la devise qui suit le
> deuxième montant n'est pas supprimée ; elle reste dans le `SemanticQuery` (`dt`, `dinars`).
> L'impact sur la similarité est faible, mais le nettoyage n'est pas parfait (voir
> [limites](#limites-et-pistes-damélioration)).

### Détection de catégorie

`ProductCategoryMatcher` devine la catégorie la plus probable (information affichée dans la
réponse, elle ne filtre pas la recherche) :

1. Tokenisation `[\p{L}\p{N}]+`, mots de 3 lettres minimum ;
2. Suppression d'une liste de **stop words** français (`je`, `cherche`, `pour`, `pas`, `cher`...) ;
3. Déduplication ;
4. Pour **chaque mot-clé** : appel `POST /api/embed`, puis `CosineDistance` avec chaque
   catégorie indexée ;
5. Similarité = `1 - distance` ;
6. Score final = `meilleur_mot × 0.70 + deuxième_mot × 0.30` ;
7. Retour de la catégorie au score maximal.

> Coût : **un appel Ollama par mot-clé**. Une requête de 5 mots = 5 appels d'embedding
> supplémentaires. C'est le principal levier d'optimisation de la recherche.

### Recherche vectorielle

Le cœur de la requête SQL générée par EF Core :

```csharp
var candidates = await productQuery
    .Select(e => new
    {
        Produit = e.Produit,
        Similarity = 1.0 - e.Embedding.CosineDistance(queryVector)
    })
    .OrderByDescending(x => x.Similarity)
    .Take(50)
    .ToListAsync(cancellationToken);
```

Puis :

- filtre `Similarity >= 0.50` ;
- projection (id, nom, description, prix, stock, image, catégorie, similarité arrondie à 4) ;
- tri final selon l'intention :

| Intention | Tri appliqué |
|---|---|
| `Cheapest` | prix croissant |
| `Budget` | prix croissant |
| `BestValue` | similarité décroissante, puis prix croissant |
| `None` | similarité décroissante |

- conservation des **5 meilleurs** résultats.

### Format de réponse

```json
{
  "success": true,
  "result": {
    "query": "souris sans fil pas chère entre 50 et 150 dt en stock",
    "semanticQuery": "souris sans fil dt",
    "selectedCategory": {
      "id": 3,
      "nom": "Informatique",
      "similarity": 0.8123
    },
    "filters": {
      "minPrice": 50,
      "maxPrice": 150,
      "inStockOnly": true,
      "priceIntent": "Cheapest"
    },
    "total": 2,
    "products": [
      {
        "id": 12,
        "nom": "Souris sans fil Logitech M185",
        "description": "Souris compacte, récepteur USB",
        "prix": 89.00,
        "quantiteDisponible": 7,
        "image": "/images/9f2c1a7b8d4e4c1f9a6b2e3d4c5f6a7b.png",
        "categorie": "Informatique",
        "similarity": 0.7734
      }
    ]
  }
}
```

La réponse est **explicable** : on voit la requête nettoyée, les filtres réellement appliqués,
la catégorie devinée et le score de chaque produit.

### Schéma de données vectoriel

| Table | Colonne | Type | Contrainte |
|---|---|---|---|
| `produit_emb` | `id` | `bigint` | PK |
| | `produit_id` | `int` | FK `produits(id)`, **unique**, `ON DELETE CASCADE` |
| | `embedding` | `vector(1024)` | non null |
| | `model_name` | `varchar(100)` | `bge-m3` |
| | `source_hash` | `varchar(64)` | SHA-256 hexadécimal |
| | `indexed_at` | `timestamptz` | date de dernière indexation |
| `categorie_emb` | `id` | `bigint` | PK |
| | `categorie_id` | `int` | FK `categories(id)`, **unique**, `ON DELETE CASCADE` |
| | `embedding` | `vector(1024)` | non null |
| | `model_name` | `varchar(100)` | `bge-m3` |
| | `source_hash` | `varchar(64)` | SHA-256 hexadécimal |
| | `indexed_at` | `timestamptz` | date de dernière indexation |

### Endpoints IA

#### Recherche sémantique

```bash
curl -X POST http://localhost:5186/api/products/semantic-search \
  -H "Content-Type: application/json" \
  -d '{"query":"casque entre 100 et 300 dt en stock"}'
```

Réponse `400 Bad Request` si `query` est vide ou composée uniquement d'espaces.

#### Indexation

```bash
curl -X POST http://localhost:5186/api/embeddings/categories/index
curl -X POST http://localhost:5186/api/embeddings/products/index
```

#### Tests Ollama

```bash
# Embedding : renvoie la dimension et les 5 premières composantes
curl -X POST http://localhost:5186/api/ai/test/embedding \
  -H "Content-Type: application/json" \
  -d '{"text":"clavier mécanique"}'

# Chat : assistant commercial (démo)
curl -X POST http://localhost:5186/api/ai/test/chat \
  -H "Content-Type: application/json" \
  -d '{"message":"Bonjour, je cherche un clavier"}'
```

```json
{ "success": true, "model": "bge-m3", "dimensions": 1024, "preview": [0.0123, -0.0456, 0.0789, 0.0011, -0.0203] }
```

```json
{ "success": true, "model": "qwen3:4b", "response": "Bonjour ! Quel type de clavier recherchez-vous ?" }
```

> En cas d'erreur Ollama, ces endpoints renvoient `502` avec le détail du message.

### Requêtes de test

| # | Requête | `semanticQuery` | Filtres | Intention | Résultat attendu |
|---|---|---|---|---|---|
| 1 | `souris` | `souris` | — | `None` | Produits proches de « souris » |
| 2 | `souris sans fil` | `souris sans fil` | — | `None` | Souris sans fil en tête |
| 3 | `clavier mécanique pas cher` | `clavier mécanique` | — | `Cheapest` | Claviers mécaniques triés par prix |
| 4 | `casque entre 100 et 300 dt` | `casque dt` ⚠️ | 100 – 300 | `None` | Casques dans la fourchette |
| 5 | `écran moins de 500` | `écran` | max 500 | `None` | Écrans ≤ 500 |
| 6 | `pc portable à partir de 1500` | `pc portable` | min 1500 | `None` | Portables ≥ 1500 |
| 7 | `produits disponibles en stock` | `produits` | stock > 0 | `None` | Uniquement les produits en stock |
| 8 | `meilleur rapport qualité prix smartphone` | `smartphone` | — | `BestValue` | Pertinence puis prix |
| 9 | `budget moyen pour une imprimante` | `pour une imprimante` | — | `Budget` | Imprimantes triées par prix |
| 10 | `un cadeau pour un gamer` | `un cadeau pour un gamer` | — | `None` | Produits gaming / accessoires |
| 11 | `quelque chose pour taper du texte` | inchangé | — | `None` | Claviers (sémantique pure) |
| 12 | `télévision 4k 55 pouces pas chère` | `télévision 4k 55 pouces` | — | `Cheapest` | TV 4K 55" triées par prix |
| 13 | `de 50 à 100 dinars` | `dinars` ⚠️ | 50 – 100 | `None` | Cas limite : le mot « dinars » reste |
| 14 | `wireless mouse` | inchangé | — | `None` | Doit fonctionner (modèle multilingue) |
| 15 | `clavie mecanique` | inchangé | — | `None` | Tolérance aux fautes de frappe |
| 16 | `moins de 0` | `moins de 0` (repli) | max 0 | `None` | Aucun résultat (prix ≥ 0.01) |
| 17 | `""` ou `"   "` | — | — | — | `400` « La recherche est obligatoire. » |

**Points à observer dans chaque réponse** :

- `semanticQuery` : texte réellement vectorisé ;
- `filters` : contraintes effectivement appliquées ;
- `selectedCategory.similarity` : score de la catégorie devinée ;
- `products[].similarity` : toujours ≥ `0.50`, maximum 5 produits.

### Limites et pistes d'amélioration

| Limite | Impact | Piste |
|---|---|---|
| Dépendance à Ollama local | Recherche/indexation indisponibles si Ollama est arrêté | Health-check, dégradation gracieuse, modèle distant |
| Réindexation globale `O(n)` après chaque CRUD | Latence sur un gros catalogue | Indexer uniquement l'entité modifiée |
| `SaveChanges` par produit | N transactions pendant l'indexation | Un seul `SaveChanges` après la boucle |
| `model_name = 'bge-m3'` codé en dur | Changer `EmbeddingModel` n'est pas pris en compte | Lire le modèle depuis la configuration |
| Dimension 1024 codée en dur | Impossible de changer de modèle sans migration | Rendre la dimension configurable |
| Seuil `0.50` et pondération `70/30` arbitraires | Qualité variable selon le catalogue | Évaluer sur un jeu de requêtes, ajuster |
| Pas de cache de recherche | Requêtes répétées coûteuses | Cache mémoire ou Redis |
| Un appel Ollama par mot-clé (matcher) | Recherche lente sur les longues requêtes | Ne garder que les 2-3 mots les plus significatifs |
| Devise résiduelle après un intervalle | `entre 100 et 300 dt` laisse `dt` dans `semanticQuery` | Étendre le nettoyage pour consommer la devise finale |
| `catch (Exception)` masque l'annulation | Requêtes non annulables proprement | Distinguer `OperationCanceledException` |
| Pas d'index HNSW dans le schéma livré | Recherche exacte, plus lente | Ajouter un index `vector_cosine_ops` |
| Pas de migrations EF | Base non reproductible | Script SQL versionné ou migrations EF |
| Aucun test automatisé | Risque de régression | Tests unitaires analyzer + tests d'intégration |

---

## Sécurité et points d'attention

> ⚠️ Projet pédagogique : **ne pas exposer tel quel en production** sans corriger les points
> ci-dessous.

| Sévérité | Point | Détail | Correctif recommandé |
|---|---|---|---|
| 🔴 Critique | `POST /api/admin/auth/register` est **anonyme** | N'importe qui peut créer un administrateur | `[Authorize(Roles = "Admin")]` ou `[Authorize]` sur la classe + `[AllowAnonymous]` sur `login` |
| 🟠 Élevé | Endpoints IA publics | Réindexation et chat coûteux accessibles sans authentification | `[Authorize(Roles = "Admin")]` + rate-limiting |
| 🟠 Élevé | `GET /api/test-db` public | Expose un diagnostic d'infrastructure | Supprimer ou protéger |
| 🟡 Moyen | Pas de rate-limiting | Login et recherche brute-forçables / spam | `AddRateLimiter` |
| 🟡 Moyen | Mot de passe : `MinLength(8)` uniquement | Politique faible | Exiger majuscule, chiffre, caractère spécial |
| 🟡 Moyen | Double `AddDbContext` dans `Program.cs` | Configuration redondante et confuse | Supprimer le premier bloc |
| 🟢 Faible | CORS limité aux origines du frontend | ✅ Correct | Maintenir une liste blanche stricte |
| 🟢 Faible | Secrets en user-secrets | ✅ Jamais versionnés | Garder `appsettings.Development.json` dans `.gitignore` |

Bonnes pratiques déjà en place :

- mots de passe hachés avec **BCrypt** ;
- JWT signé HMAC-SHA256 avec validation issuer/audience/lifetime ;
- filtre `[ClientActif]` qui bloque les comptes désactivés malgré un token encore valide ;
- vérification systématique de la propriété des ressources (`ClientId == User.GetUserId()`) ;
- décrémentation de stock **atomique** et transactionnelle ;
- secrets absents du dépôt (`.gitignore`).

---

## Roadmap

- [ ] Protéger `POST /api/admin/auth/register`.
- [ ] Protéger les endpoints IA et `/api/test-db`.
- [ ] Ajouter un rate-limiting sur l'authentification et la recherche.
- [ ] Versionner le schéma SQL (script ou migrations EF Core).
- [ ] Indexer uniquement l'entité modifiée au lieu de tout le catalogue.
- [ ] Regrouper les `SaveChanges` de l'indexation produits.
- [ ] Ajouter les index HNSW pgvector.
- [ ] Rendre le modèle et la dimension configurables (fin du `bge-m3` codé en dur).
- [ ] Ajouter un cache de recherche et un health-check Ollama.
- [ ] Écrire des tests unitaires (`ProductSearchQueryAnalyzer`) et d'intégration (recherche).
- [ ] Ajouter un `Dockerfile` et un `docker-compose` (PostgreSQL + Ollama).

---

## Remerciements

- [Ollama](https://ollama.com/) pour l'exécution locale des modèles.
- [BAAI bge-m3](https://huggingface.co/BAAI/bge-m3) pour les embeddings multilingues.
- [pgvector](https://github.com/pgvector/pgvector) pour la recherche vectorielle dans PostgreSQL.
- [Scalar](https://scalar.com/) pour l'interface de documentation interactive.

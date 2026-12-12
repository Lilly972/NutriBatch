# NutriBatch

NutriBatch est un planificateur hebdomadaire de repas avec catalogue nutritionnel, calcul automatique d'une liste de courses et journal photo communautaire.

## Architecture

La solution se trouve dans `tp-aspire/demo/MyApp/MyApp.sln` et conserve l'architecture Aspire du TP :

- **MyApp.AppHost** : orchestre SQL Server, Keycloak, l'API et le front-end.
- **MyApp.ApiService** : API REST pour recettes, plannings, courses et modération.
- **MyApp.Web** : interface Blazor interactive; le serveur transmet le jeton OIDC en Bearer vers l'API.
- **MyApp.Persistence** : entités EF Core, `TodoDbContext` et initialisation des données de démonstration.
- **MyApp.Contracts** : DTOs partagés par le front-end, l'API et les tests.
- **MyApp.Contracts.Tests** : tests des contrats JSON et de validation existants.
- **MyApp.ServiceDefaults** : découverte de services, résilience, télémétrie et contrôles de santé.
- **tp-aspire/keycloak** : realm NutriBatch et script de configuration des mots de passe de démonstration.

La base `nutribatch` est mise à jour par les migrations EF Core au démarrage de l'API et alimentée lorsqu'elle ne contient pas encore de recettes. Le jeu initial comprend six recettes, chacune identifiée par son pays d'origine, et trois publications photo de démonstration. Le catalogue peut être filtré par pays sur l'accueil et dans le planning; les administrateurs peuvent renseigner le pays lors de la création d'une recette.

Le planning permet de choisir de 1 à 6 portions par repas; la liste de courses ajuste les ingrédients selon ce nombre. Depuis `/planner`, les repas manquants d'une semaine peuvent être générés selon l'objectif calorique quotidien, ou copiés depuis la semaine précédente sans écraser les créneaux occupés.

Le journal communautaire utilise SignalR (`/hubs/community`) pour actualiser le mur photo en direct après un repas partagé ou une modération. Un worker supprime chaque jour les repas planifiés non cuisinés datant de plus de 30 jours. Les calculs de liste de courses et de bilan calorique disposent de tests paramétrés xUnit, compatibles avec le runner `dotnet test`/VSTest actuellement configuré.

Une base conservée d'une ancienne version, créée avec `EnsureCreatedAsync`, n'a pas d'historique de migrations. Si son schéma correspond à `InitialCreate`, marquez cette migration comme appliquée avant le premier démarrage mis à jour (sinon EF tentera de recréer les tables). Pour une base neuve, la migration est appliquée automatiquement.

## Prérequis

- .NET SDK 10
- Docker Desktop démarré (mode Aspire)
- Git

## Lancer avec .NET Aspire

Depuis la racine du dépôt :

```powershell
dotnet run --project tp-aspire\demo\MyApp\MyApp.AppHost\MyApp.AppHost.csproj
```

Le tableau de bord Aspire affiche les URL des services. Ouvrez le front-end sur son URL HTTPS; Keycloak est disponible sur `https://localhost:8090`.
L'AppHost augmente la limite d'en-tête HTTP de Keycloak à `32k` via `QUARKUS_HTTP_LIMITS_MAX_HEADER_SIZE`; `KC_HTTP_MAX_QUEUED_REQUESTS` règle la file des requêtes, pas la taille des en-têtes. Le client OIDC désactive PAR et limite à cinq minutes la durée des cookies temporaires de corrélation et de nonce.

### Comptes de démonstration Keycloak

Le realm importe les comptes suivants :

| Identifiant | Rôle |
| --- | --- |
| `user@nutribatch.fr` | `User` — `NutriBatchUserDemo2026!` |
| `admin@nutribatch.fr` | `User`, `Admin` — `NutriBatchAdminDemo2026!` |

Ces mots de passe sont des identifiants publics de démonstration uniquement, à utiliser sur une instance locale d'évaluation. Ne les utilisez jamais en production ni sur une instance exposée. Ils sont inclus dans l'import Realm pour rendre les comptes immédiatement utilisables. Si le Realm existe déjà dans un volume persistant, les fichiers d'import ne sont pas rejoués; définissez les mots de passe via le script d'administration :

```powershell
$env:KEYCLOAK_ADMIN = 'identifiant-admin-local'
$env:KEYCLOAK_ADMIN_PASSWORD = 'mot-de-passe-admin-local'
$env:NUTRIBATCH_USER_PASSWORD = 'NutriBatchUserDemo2026!'
$env:NUTRIBATCH_ADMIN_PASSWORD = 'NutriBatchAdminDemo2026!'
.\tp-aspire\keycloak\configure-test-users.ps1
```

Le script cible par défaut `https://localhost:8090` (Keycloak lancé par Aspire). Pour un Keycloak autonome en HTTP, définissez également `$env:KEYCLOAK_URL = 'http://localhost:8090'`. Ces identifiants sont réservés à l'évaluation locale.

## Mode sans Docker

Le mode autonome contourne Aspire et Docker. Il requiert une instance locale de SQL Server et une instance Keycloak native (ou déjà disponible) sur le port 8090. Importez `tp-aspire/keycloak/nutribatch-realm.json` dans cette instance Keycloak et configurez les deux mots de passe avec le script ci-dessus.

Dans un premier terminal PowerShell, configurez la connexion locale puis lancez l'API :

```powershell
$env:ConnectionStrings__nutribatch = 'Server=localhost;Database=NutriBatch;Trusted_Connection=True;TrustServerCertificate=True'
$env:Authentication__Authority = 'http://localhost:8090/realms/nutribatch'
dotnet run --project tp-aspire\demo\MyApp\MyApp.ApiService\MyApp.ApiService.csproj
```

Dans un second terminal, utilisez le profil HTTPS de Blazor et indiquez l'URL de l'API :

```powershell
$env:Api__BaseUrl = 'https://localhost:7379'
$env:Authentication__Authority = 'http://localhost:8090/realms/nutribatch'
dotnet run --project tp-aspire\demo\MyApp\MyApp.Web\MyApp.Web.csproj --launch-profile https
```

Le profil HTTPS de l'API écoute sur `https://localhost:7379`; acceptez ou approuvez le certificat de développement .NET si nécessaire.

## Vérification

```powershell
dotnet build tp-aspire\demo\MyApp\MyApp.sln --configuration Release
dotnet test tp-aspire\demo\MyApp\MyApp.sln
```

Les endpoints publics du catalogue et du journal photo ne nécessitent pas de session. Le planning et la liste de courses nécessitent une connexion; les routes d'administration exigent le rôle `Admin`.

# Rocket Clicker Game Server API

Backend du projet "Rocket Clicker", réalisé dans le cadre du module Service Web .NET.
Ce projet expose une API REST ainsi que des hubs temps réel pour la gestion d'un jeu incrémental multijoueur.

## Membres du Groupe

| Nom | Groupe |
| --- | :---: |
| Lucas CHANET | F2 |
| Lucas CHAULIAC | F5 |
| Marin CHAUVET | F2 |
| Dylan FLOTTE | F5 |

## 🛠 Stack Technique

* **Framework** : .NET 9.0
* **Type** : ASP.NET Core Web API
* **ORM** : Entity Framework Core (Migrations activées)
* **Temps réel** : SignalR (Hubs)
* **Tests** : xUnit / Moq

## Installation et Lancement

### Prérequis
* .NET SDK 9.0 installé.
* ReportGenerator :
    ```bash
    dotnet tool install -g dotnet-reportgenerator-globaltool
    ```

### Démarrage rapide

1.  **Cloner le dépôt**
2.  **Restaurer les dépendances et construire le projet :**
    ```bash
    dotnet build
    ```
3.  **Lancer l'API :**
    ```bash
    cd GameServerApi
    dotnet run
    ```

4.  **Lancer les tests unitaires :**
    ```bash
    dotnet test --collect:"XPlat Code Coverage"
    ```

5.  **Générer un rapport :**
    ```bash
    reportgenerator -reports:TestResults/**/coverage.cobertura.xml -targetdir:coveragereport -reporttypes:Html
    ```
    puis ouvrir **coveragereport/index.html** pour visualiser le rapport.

## Identifiants de Test (Seed Data)

Pour tester l'authentification et les droits d'accès :

| Rôle | Pseudo | Mot de passe |
| :--- | :--- | :--- |
| **Utilisateur** | `user` | `123` |
| **Administrateur** | `admin` | `123` |

## Architecture du Projet

L'architecture suit une séparation classique des responsabilités :

* **`Controllers/`** : Points d'entrée de l'API REST.
* **`Hubs/`** : Gestion des websockets pour le temps réel (SignalR).
* **`Services/`** : Logique métier (Business Logic Layer).
* **`Models/`** : Entités de la base de données et DTOs.
* **`Migrations/`** : Historique des modifications du schéma de base de données (Inventory, User, Progression).
* **`Middlewares/`** : Gestion transversale des requêtes HTTP.
* **`Configuration/`** : Paramétrage des services et de l'injection de dépendances.

## Fonctionnalités Principales

* Authentification et gestion des utilisateurs.
* Système d'inventaire et d'objets (`Inventory`, `Item`).
* Gestion de la progression du joueur (`Progression`).
* Communication temps réel client/serveur.
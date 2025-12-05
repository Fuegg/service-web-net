# Service Web net

## Groupe :
Lucas CHANET F2  
Lucas CHAULIAC F5  
Marin CHAUVET F2  
Dylan FLOTTE F5

## Utilisateurs :
  "pseudo": "fieg",  
  "mdp": "123"

## IMPORTANT :

branches features : 
- on commit 
- si vous voulez récupérer le travail de develop
- on merge (git merge develop)

branche develop :
- on recup le travail de la feature (UNIQUEMENT SI ça MARCHE) 
- on veut garder develop au maximum opérationel
- faire git merge feature/nom_de_la_feature
- git push

branch master : 
- quand on a reglé les problèmes liés à la fusion des plusieurs features dans develop
- on fera ça ensemble mais 
- on veut une version présentable, fonctionnelle, sans bugs

Si vous voulez travailler sur autre chose : 
- créer une nouvelle branche liée au sujet
- en mergeant le travail de develop comme ça vous reparter sur la base de develop
- si problème dans feature, pas grave

## Update une DB
- dotnet ef migrations remove -c UserContext
- dotnet ef migrations add UpdateUserColumns -c UserContext
- dotnet ef database update -c UserContext
Si la derniere commande ne fonctionne pas, supprimer la DB et refaire la commande

  # A FAIRE

  IL FAUT CHANGER LES ERREURS QUE CHAUCHAU A FAIT PARCE QU'ELLES SONT NULLES
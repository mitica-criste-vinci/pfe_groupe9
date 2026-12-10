# Scénario « projets futurs » : une application évolutive

Kineline n'a pas besoin d'un développeur pour faire évoluer son offre. Depuis l'interface, le gestionnaire peut ajouter :

- **de nouveaux abonnements**, y compris des combinés entre deux activités ;
- **de nouvelles activités**, qui apparaissent aussitôt partout dans l'application ;
- **de nouveaux horaires**, dont les séances sont planifiées automatiquement.

Le scénario se joue **en direct** : rien n'est créé à l'avance par le script de démonstration.

## Préparation

1. Base de données à jour : `dotnet ef database update` dans `backend`.
2. Données de démonstration : `dotnet run -- --seed-demo` dans `backend`, puis lancer l'API et le frontend comme d'habitude.
3. Comptes utilisés (mot de passe `KinelineDemo2027`) :
   - gestionnaire : `gestion@demo.kineline.be`
   - cliente : `marie.lambert@demo.kineline.be`

## Partie 1 : un abonnement combiné Aquapower + Aquagym

Connecté en gestionnaire :

1. **Administration → Gérer les abonnements**, onglet **« Activités, formules & horaires »**. Les activités et les combinés y sont repliés : une ligne chacun, avec leur état, leurs formules et leurs créneaux. Le filtre et « Tout déplier » aident quand l'offre grandit.
2. Cliquer sur **« + Créer un combiné »** en haut de l'onglet.
3. Remplir la fenêtre :

   | Champ | Valeur |
   |---|---|
   | Première activité | Aquapower |
   | Seconde activité | Aquagym |
   | Nombre de séances | 10 |
   | Validité (semaines) | 15 |
   | Prix (€) | 120 |
   | Sortie du combiné | 01/03/2027 (facultatif) |
   | Nom affiché aux clients | cliquer sur « Utiliser « Combiné 5 + 5 · 15 semaines » » |

   La fenêtre affiche « 5 séances Aquapower + 5 séances Aquagym ».
4. Créer la formule. Une nouvelle section **« Combiné Aquapower + Aquagym »** apparaît, sous celle du combiné Aquabike + Aquapower. Chaque combiné a sa propre section, avec ses formules et un bouton « + Ajouter une formule à ce combiné ».

**Ce qu'on montre côté client :**
- sur l'**accueil**, un encart « Nouveau » met le combiné en avant : « Regardez notre nouvelle formule : combinez Aquapower et Aquagym avec un seul abonnement, par exemple 5 séances de chaque pour 120 €. Disponible à partir du 1er mars 2027, déjà en prévente. » Il reste affiché pendant 30 jours après la création (ou la sortie) ;
- sur la page **Abonnements**, la section « Combiné Aquapower + Aquagym » reprend cette accroche ;
- avec une date de sortie, le combiné est en **prévente** : un client peut l'acheter tout de suite, son abonnement commence le 1er mars. Si le gestionnaire repousse la sortie, les abonnements déjà vendus sont décalés.

## Partie 2 : une nouvelle activité, le Pilates Reformer

Toujours en gestionnaire, dans le même onglet :

1. Cliquer sur **« + Créer une activité »**.
2. **Présentation :**

   | Champ | Valeur |
   |---|---|
   | Nom | Pilates Reformer |
   | Accroche | Renforcement profond sur machine, en petit groupe. |
   | Description | Sur un reformer (chariot coulissant et ressorts), vous travaillez la posture, la sangle abdominale et la souplesse. |
   | Lancement | 01/02/2027 |

3. **Formules (au moins une) :** 10 séances, 12 semaines, 150 €. La fenêtre propose le nom « 10 séances · 12 semaines » et calcule le prix par séance (15 €).
4. **Horaire de la semaine (au moins un créneau) :** mardi, 18:30, 50 minutes, 8 places, coach Julie.
5. Cliquer sur **« Créer l'activité »**.

**La règle métier à montrer.** Une activité proposée aux clients doit toujours avoir **au moins un abonnement** et **au moins une séance par semaine** :

- **À la création :** sans formule ou sans créneau, l'activité est refusée, avec un message qui explique pourquoi.
- **Ensuite :** l'application refuse de retirer la dernière formule en vente ou de supprimer le dernier créneau d'une activité active.
- **Pour désactiver un abonnement ou un créneau :** le gestionnaire en ajoute d'abord un autre, ou ferme l'activité avec l'interrupteur « Activité ouverte ».

**Ce qu'on montre côté client** (se déconnecter, ou ouvrir une fenêtre privée) :

- le menu **Activités** de l'en-tête propose **Pilates Reformer**, avec sa propre page et son horaire de la semaine ;
- le **calendrier des séances** affiche les séances du mardi à 18h30 pour les trois prochains mois, et le filtre « Pilates Reformer » apparaît ;
- la page **Abonnements** contient la section Pilates Reformer avec la formule à 150 € ;
- avant le lancement, l'activité est **annoncée** : un badge « À partir du 1er février 2027 » apparaît sur l'accueil et sur sa page, et ses séances ne sont au calendrier qu'à partir de cette date ;
- connectée en tant que Marie, la cliente peut déjà acheter la formule (**prévente**) : son abonnement est « à venir » et ne commence que le 1er février, sa validité ne court qu'à partir de là. Elle peut réserver ses premières séances dès maintenant.

**Variante : décaler le lancement.** Dans l'en-tête du bloc Pilates Reformer, changer la date de lancement (par ex. au 08/02/2027) :
- les séances vides d'avant la nouvelle date sont retirées ;
- les abonnements achetés en prévente sont décalés au nouveau lancement, avec la même durée.

**Une formule peut aussi avoir sa propre date de mise en vente.** Dans « + Ajouter une formule », le champ « En vente à partir du » permet de préparer par exemple un nouveau tarif au 01/03/2027. Avant cette date, la formule n'est visible que par le gestionnaire (« En vente à partir du 1er mars 2027 ») : ni le site ni la caisse ne la proposent.

## Partie 3 : faire évoluer l'horaire

Dans le bloc **Pilates Reformer** :

1. **« + Ajouter un créneau »** : jeudi, 10:00, 50 minutes, 8 places. Le message confirme le nombre de séances ajoutées au calendrier.
2. **Modifier** ce créneau et le passer au vendredi à 11:00 :
   - les séances du jeudi **sans aucune réservation** sont retirées du calendrier ;
   - les séances du vendredi sont créées ;
   - une séance qui a déjà des inscrits reste en place, et le gestionnaire décide s'il l'annule (les clients sont alors prévenus et recrédités).
3. **Supprimer** ce créneau : mêmes règles. Supprimer le créneau du mardi est en revanche refusé, car c'est alors le dernier.

## Ce que cela démontre

- **Aucune activité n'est codée en dur** dans le frontend. Le menu, les pages d'activité, le calendrier, la page Abonnements et la caisse sont construits à partir des activités enregistrées en base.
- **Les règles métier sont vérifiées par l'API**, pas seulement par l'interface. Un appel direct à l'API ne peut pas créer une activité sans formule ni horaire.
- **Les séances suivent l'horaire automatiquement.** Elles sont planifiées trois mois à l'avance, les jours fériés et les fermetures sont respectés, et une séance réservée n'est jamais supprimée sans décision du gestionnaire.

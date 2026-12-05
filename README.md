# Défi CESI - Mascotte

Le jeu intègre une mascotte/assistant, nommé Nav-E.  
Il s'agit évidemment d'une référence à la célèbre assistante Navi dans The Legend Of Zelda: Ocarina Of Time.  
Nav-E est un robot chat, à priori elle est une Navigatrice Experte du musée, mais apparemment elle découvre en même temps que nous...  

### Situations déclenchantes:
- Trigger Volume "Companion Zone": Lorsque le joueur entre dans ce volume, Nav-E se dirige vers un point spécifique duquel elle se mettra à parler. Les controles du joueur sont bloqués.
- Trigger Volume "Dialogue Trigger": Lorsque le joueur entre dans ce volume, Nav-E se met spontanément à penser ou dire le dialogue lié au volume. Ses pensées et paroles sont affichées au dessus de sa tête.
- Trigger Event: Pour certaines actions, notamment tous les interactables, j'ai rajouté un système de souscriptions à un évenement, qui force Nav-E a dire (sauf en mode silencieux) ce qui est entré dans les paramètres passés à l'event. C'est un système assez simple.
  - A la fin de la lecture d'un lecterne, Nav-E peut réagir (un seul implémenté actuellement, faute de temps)
  - A la pression d'un bouton, Nav-E peut dire une unique fois un commentaire, ou la pression peut activer un volume qui fera parler Nav-E si le joueur s'y rend.
  - Lors de l'enregistrement d'un clone, un signal peut être envoyé pour forcer Nav-E à parler, mais dans le jeu livré, il n'a été utilisé que pour activer un volume qui fait parler Nav-E.


# Metodologia di sviluppo e governance dell'AI

La realizzazione di questo PoC è stata anche un'occasione per mostrare un modello di sviluppo software basato sull'utilizzo strutturato di agenti AI.

L'approccio adottato si distingue dal cosiddetto *vibe coding*: anziché delegare all'intelligenza artificiale la costruzione del prodotto attraverso una successione di prompt, ho impostato il lavoro secondo principi consolidati di ingegneria del software, definendo requisiti, vincoli architetturali, standard qualitativi e criteri di accettazione.

L'obiettivo è sfruttare la capacità produttiva dell'AI mantenendo il controllo delle decisioni, della qualità e dell'evoluzione del progetto.

## Definizione delle regole di sviluppo

Prima dell'implementazione sono state definite direttive esplicite per gli agenti, raccolte nel file [AGENTS.md](https://github.com/robertopisati/demo-pagamenti-condomini/blob/main/AGENTS.md).

Queste comprendono:

- Principi architetturali e separazione delle responsabilità.
- Coding standard, leggibilità e manutenibilità.
- Correttezza dei processi finanziari e integrità dei dati.
- Sicurezza, gestione degli errori e logging.
- Strategie di testing e criteri di qualità.
- Regole operative, limiti di autonomia e approvazioni.

Le direttive costituiscono un riferimento persistente e condiviso, indipendente dalla singola sessione di lavoro con l'agente.

## Organizzazione e controllo dello sviluppo

Lo sviluppo è stato organizzato per milestone, seguendo un processo incrementale:

1. Definizione dei requisiti e dei criteri di accettazione.
2. Elaborazione e revisione del piano implementativo.
3. Approvazione e implementazione assistita dall'AI.
4. Revisione del codice, testing e verifiche funzionali.
5. Aggiornamento della documentazione e approvazione delle modifiche.
6. Integrazione tramite pull request e controlli CI.

Gli agenti possono proporre soluzioni e alternative, ma non modificare autonomamente requisiti, decisioni architetturali o perimetro delle attività.

La roadmap, il registro delle decisioni e il passaggio di consegne assicurano continuità tra le sessioni di sviluppo, preservando il contesto, le motivazioni delle scelte e lo stato delle verifiche.

[Roadmap](https://github.com/robertopisati/demo-pagamenti-condomini/blob/main/ROADMAP.md) · [Decisioni](https://github.com/robertopisati/demo-pagamenti-condomini/blob/main/DECISIONS.md) · [Prompt di esempio](https://github.com/robertopisati/demo-pagamenti-condomini/blob/main/prompts/M2-data-layer.md) · [Passaggio di consegne](https://github.com/robertopisati/demo-pagamenti-condomini/blob/main/HANDOFF.md)

## Controllo della qualità

Il codice prodotto con il supporto dell'AI è soggetto agli stessi criteri qualitativi del codice sviluppato tradizionalmente.

La correttezza non viene valutata esclusivamente sulla base della compilazione o del funzionamento apparente dell'applicazione, ma attraverso code review, test unitari e di integrazione, verifiche su SQL Server, collaudi funzionali con Postman e controlli automatizzati mediante GitHub Actions.

Un esempio concreto è la revisione della paginazione delle notifiche: un problema di consistenza in presenza di inserimenti concorrenti è stato riprodotto su SQL Server, corretto mediante paginazione a cursore e coperto da un test di regressione. [Pull request della correzione](https://github.com/robertopisati/demo-pagamenti-condomini/pull/9)

## Responsabilità e limiti

L'utilizzo dell'AI non elimina la necessità di competenze tecniche, capacità di analisi e spirito critico. Al contrario, richiede particolare attenzione nella valutazione delle soluzioni proposte, delle assunzioni implicite e dei risultati dichiarati dagli agenti.

Il codice deve rimanere comprensibile, verificabile, modificabile e manutenibile anche senza il supporto dell'AI.

Il principio alla base della metodologia è delegare parte del lavoro implementativo, non la responsabilità ingegneristica. La direzione tecnica, le decisioni e l'accettazione dei risultati rimangono responsabilità umane.

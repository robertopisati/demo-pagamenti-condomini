# Roadmap operativa del PoC

Piano di lavoro interno per il solo esercizio dimostrativo; non è una roadmap di un prodotto esistente.

| Milestone | Stato | Criteri di accettazione |
|---|---|---|
| M0 — Environment Setup | Completata | SDK, Git, VS Code, Codex e clone funzionanti |
| M1 — Project Foundation | Completata | Documenti coerenti, sito compilabile, primo commit approvato |
| M2 — Data Layer | Completata | Compose avvia SQL Server 2025, migrazioni da DB vuoto, seed deterministico, FK e importi validati |
| M3 — REST API | Completata | Liste anagrafiche, creazione fattura, approvazione atomica e OpenAPI; test errori |
| M4 — Payment Engine | Da fare | CLI processa job, mock persistente, timeout e riconciliazione, doppia esecuzione senza duplicati; test concorrenti |
| M5 — Frontend | Da fare | Due viewport, liste, inserimento fattura web e approvazione mobile via REST |
| M6 — Notifications | Da fare | Entrambe le finestre ricevono aggiornamento; recupero dopo disconnessione; deduplica |
| M7 — Quality & Delivery | Da fare | Build/test CI, avvio riproducibile, reset demo, revisione sicurezza e pubblicazione autorizzata |

## Regole
Una milestone alla volta, diff piccolo, test e revisione prima del commit. Le stime sono orientative: ridurre funzionalità anziché sacrificare correttezza finanziaria. Se il tempo è limitato, priorità al percorso di successo e al test di duplicazione.

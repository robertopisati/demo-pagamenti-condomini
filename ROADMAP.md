# Roadmap operativa del PoC

Piano di lavoro interno per il solo esercizio dimostrativo; non è una roadmap di un prodotto esistente.

| Milestone | Stato | Criteri di accettazione |
|---|---|---|
| M0 — Environment Setup | Completata | SDK, Git, VS Code, Codex e clone funzionanti |
| M1 — Project Foundation | Completata | Documenti coerenti, sito compilabile, primo commit approvato |
| M2 — Data Layer | Completata | Compose avvia SQL Server 2025, migrazioni da DB vuoto, seed deterministico, FK e importi validati |
| M3 — REST API | Completata | Liste anagrafiche, creazione fattura, approvazione atomica e OpenAPI; test errori |
| M3bis — Authentication & Authorization | Completata | Account demo Identity, login HTTPS e JWT a scadenza breve, policy con 401/403, limitazione tentativi, attore persistito, migrazioni da zero e da M3, Swagger, suite Postman e test automatici |
| M4 — Payment Engine | Completata | CLI processa job, mock persistente, timeout e riconciliazione, doppia esecuzione senza duplicati; test concorrenti |
| M5 — Frontend | Completata | Login nelle due viewport, JWT in memoria, nuovo accesso alla scadenza, liste, inserimento fattura web e approvazione mobile via REST |
| M6 — Notifications | Completata | Hub autenticato, aggiornamento desktop e mobile, lettura condivisa per utente, chiusura alla scadenza del JWT, riconnessione, recupero REST e deduplica |
| M7 — Quality & Delivery | Completata | Build/test CI, avvio riproducibile, reset demo, revisione sicurezza e pubblicazione autorizzata |
| M8 — Secure External Integrations | Completata | Release prevista `v1.1.0-poc`. Branch e PR separati per sottofase. |
| M8.1 — Two-Factor Authentication | Completata | Enrollment protetto, TOTP obbligatorio, recupero monouso, anti-replay atomico, JWT MFA, migrazione, UI, test SDK e Compose |
| M8.2 — Role-Based Authorization | Completata | Administrator e InvoiceApprover, MFA individuale, notifiche personali e audit in un unico studio |
| M8.3 — Document Integration Design | Completata | Verificate fattibilità e licenze PAdES. Definiti contratto, dati, autorizzazioni e notifiche in [ADR-0007](docs/adr/0007-document-validation.md). |
| M8.4 — Document Validation & Workflow | Completata | Generare i due PDF, integrare simulatore HTTPS, migrazione, API, Blazor e Postman. Verificare approvazione e notifica solo dopo esito positivo, anche in Compose. |
| M8.5 — Quality & Release | Completata | Verificare regressioni, quality gate, avvio locale e Docker, documentazione e due scenari demo. Preparare `v1.1.0-poc`. |

M7.1 — Quality & Security Review completata con approvazione del responsabile tecnico il 6 dicembre 2026.

M7.2 — Containerization completata con approvazione del responsabile tecnico il 6 dicembre 2026.

M7.3 — CI/CD & Delivery completata. I workflow sono passati sulla PR #11 e su `main`. Il ruleset Protect main richiede la build documentale e il job applicativo.

M7.4 — Final Documentation & Demo approvata il 6 dicembre 2026. La PR include il collaudo Compose, la traccia dimostrativa, le schermate e la bozza delle note di release.

La release di riferimento per M7 è `v1.0.0-poc`.

Chiusura di M8.1 approvata il 16 dicembre 2026. M8.2 mantiene l’approvazione amministrativa e introduce l’approvatore con privilegi limitati. Chiusura di M8.2 approvata il 16 dicembre 2026.

Chiusura di M8.5 e M8 approvata il 17 dicembre 2026. La pubblicazione della pre-release richiede la verifica del commit finale di main e una distinta autorizzazione.

## Regole
Una milestone alla volta, diff piccolo, test e revisione prima del commit. Le stime sono orientative: ridurre funzionalità anziché sacrificare correttezza finanziaria. Se il tempo è limitato, priorità al percorso di successo e al test di duplicazione.

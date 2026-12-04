# ADR-0001 — Monolite modulare

**Stato:** baseline del PoC.

**Contesto:** un singolo processo funzionale attraversa API, persistenza e worker. Il progetto privilegia una gestione operativa semplice e transazioni locali.

**Alternative:** monolite non strutturato; monolite modulare; microservizi con broker dedicato.

**Decisione:** monolite modulare, API e CLI come processi distinti con Core e Infrastructure condivisi, SQL Server e frontend responsive.

**Motivazione:** confini logici chiari senza complessità distribuita non motivata; il worker ha un ciclo di esecuzione autonomo.

**Conseguenze:** transazioni locali e deploy contenuti, ma disciplina dei confini, coordinamento concorrente e recupero dei job sono da verificare. Rivalutare la separazione solo in presenza di requisiti misurabili.

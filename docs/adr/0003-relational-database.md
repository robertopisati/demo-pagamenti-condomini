# ADR-0003 — Database relazionale

**Stato:** approvata per il PoC.

**Contesto:** anagrafiche, fatture e disposizioni richiedono integrità referenziale, precisione monetaria, transazioni e controllo della concorrenza.

**Alternative:** PostgreSQL (open source, ampia portabilità, nessun costo di licenza del motore); SQL Server (provider EF Core Microsoft, T-SQL, strumenti consolidati, gestione concorrenza con rowversion).

**Edizioni SQL Server 2025 considerate:**

- **Express:** gratuita e sufficiente per i requisiti del PoC.
- **Standard Developer:** gratuita per sviluppo e test, offre le funzionalità dell'edizione Standard.
- **Enterprise Developer:** offre le funzionalità Enterprise e potrebbe introdurre dipendenze da capacità esclusive di quell'edizione.

**Decisione:** SQL Server 2025 Standard Developer in ambiente locale, con EF Core e provider Microsoft.

**Motivazione:** ridurre curva di apprendimento e frammentazione dello stack C#/.NET, senza costi di licenza per sviluppo e test. Standard Developer mantiene il progetto entro il perimetro funzionale di Standard ed evita dipendenze da funzionalità esclusive di Enterprise. PostgreSQL soddisfa anch'esso i requisiti del motore relazionale.

**Conseguenze:** migrazioni, tipi e claim delle attività specifici del motore. Le edizioni Developer sono riservate a sviluppo e test; la scelta di un'edizione o servizio produttivo richiederà valutazione di costi, carico, disponibilità e vincoli. Non si esclude PostgreSQL in tale valutazione.

Approfondimento: [confronto e motivazioni nell'architettura](../architecture.md).

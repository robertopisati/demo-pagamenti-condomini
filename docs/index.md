---
hide:
  - toc
---
# Gestione dei pagamenti condominiali

**PoC di architettura, documentazione e codice per una piattaforma di gestione pagamenti e notifiche.**

Questo progetto raccoglie alcune idee maturate durante la preparazione a un colloquio per un ruolo di responsabilità tecnologica. Ho immaginato un possibile scenario di gestione dei pagamenti condominiali e ne ho sviluppato una rappresentazione funzionale e architetturale, accompagnata da una piccola implementazione dimostrativa prevista per rendere concrete le scelte descritte.

L'iniziativa non ha la pretesa di costituire una proposta di implementazione per un prodotto reale, né di rappresentare una soluzione migliore o peggiore rispetto a piattaforme già esistenti, delle quali non conosco l'architettura, i vincoli o lo stato di sviluppo. Le ipotesi sono formulate esclusivamente per delimitare un esercizio indipendente.

Il mio obiettivo è dimostrare interesse per il dominio applicativo, voglia di fare e capacità di tradurre un problema di business in scelte tecniche motivate, verificabili e proporzionate al contesto. Il valore della dimostrazione non sta nella completezza del prodotto, ma nella coerenza tra analisi, architettura e implementazione, nella cura dei processi finanziari e nella consapevolezza dei compromessi adottati.

## Perimetro e limitazioni

Il proof of concept (PoC) è pensato per un ambiente locale, con un account dimostrativo autenticato tramite ASP.NET Core Identity e dati esclusivamente sintetici. Le transazioni sono simulate: non sono previsti movimenti di denaro reali, collegamenti a banche, credenziali finanziarie, autenticazione produttiva o trattamento di dati personali reali. La vista mobile è un layout responsive del portale, non un'app distribuita sugli store. Sono esclusi credito, fatturazione elettronica, F24, carte, recupero crediti, pagamenti parziali e contabilità completa. Non si presume che la piattaforma detenga fondi o conceda credito.

Il portale responsive, l’[API REST di Payment Management](architecture.md#api-di-payment-management) e il [Worker CLI per il Payment Processing simulato](payment-workflow.md#payment-processing-ciclo-di-vita-della-disposizione) sono disponibili in locale. Il portale permette di registrare una fattura da desktop, approvarla da mobile e consultare lo stato dalla pagina della disposizione. Il comando **Aggiorna** recupera gli esiti elaborati dal worker. Gli aggiornamenti in tempo reale sono previsti in una fase successiva.

# ADR-0002 — Idempotenza e riconciliazione

**Stato:** baseline del PoC.

**Contesto:** un timeout dopo l'invio non permette di sapere se il provider ha eseguito il pagamento.

**Alternative:** retry automatico dopo timeout; blocco manuale di tutti gli esiti incerti; verifica dell'esito tramite riferimento stabile.

**Decisione:** chiave stabile per disposizione, mock persistente, transizioni esplicite e riconciliazione degli esiti incerti. Per recuperare un pagamento in `Processing` con lease scaduta, la transizione a `Unknown` invalida atomicamente il claim precedente e rende disponibile il job di riconciliazione. Claim e versione impediscono a un completamento tardivo di sovrascrivere uno stato più recente. Un lookup inconcludente lascia il pagamento in `Unknown` e permette di riattivare lo stesso job per verifiche successive senza reinvio.

**Motivazione:** privilegiare correttezza finanziaria e tracciabilità rispetto alla velocità apparente di recupero.

**Conseguenze:** tabella mock e job di verifica univoco per pagamento e tipo. Le transazioni applicative serializzano claim, recupero e completamento sul job. La scrittura del risultato verifica token, scadenza e `rowversion`. Il provider usa i vincoli univoci per far convergere inserimenti concorrenti sulla stessa transazione e verifica disposizione, fattura, valuta e importo associati alla chiave. Il [workflow](../payment-workflow.md) descrive i tempi e il comportamento dei batch. L'efficacia in produzione dipende anche dalle garanzie del partner reale.

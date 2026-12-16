window.downloadInvoice = (id, bytes) => {
    const link = document.createElement("a");
    link.href = URL.createObjectURL(new Blob([bytes], { type: "application/pdf" }));
    link.download = "fattura-" + id + ".pdf";
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 60000);
};

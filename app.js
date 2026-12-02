(function () {
  "use strict";

  var cacheKey = "ibms-consulta-publicada-v1";
  var sections = document.querySelectorAll("[data-table]");
  var fields = ["sigla834", "ibm", "ciaAerea"];
  var status = document.getElementById("syncStatus");
  var refresh = document.getElementById("refreshButton");
  var tables = document.getElementById("tables");
  var displayedText = null;

  function setStatus(message, type) {
    status.textContent = message;
    status.className = "sync-status" + (type ? " is-" + type : "");
  }

  function showData(text) {
    if (displayedText === text) return;
    var data = JSON.parse(text);
    if (!data || data.schemaVersion !== 1) throw new Error("Formato inválido.");

    var fragments = [];
    for (var i = 0; i < sections.length; i++) {
      var rows = data[sections[i].getAttribute("data-table")];
      if (!Array.isArray(rows)) throw new Error("Tabela inválida.");
      var fragment = document.createDocumentFragment();
      rows.forEach(function (row) {
        var tr = document.createElement("tr");
        fields.forEach(function (field) {
          if (!row || typeof row[field] !== "string") throw new Error("Linha inválida.");
          var td = document.createElement("td");
          td.textContent = row[field];
          tr.appendChild(td);
        });
        fragment.appendChild(tr);
      });
      fragments.push({ body: fragment, empty: rows.length === 0 });
    }

    for (var j = 0; j < sections.length; j++) {
      var tbody = sections[j].querySelector("tbody");
      tbody.textContent = "";
      tbody.appendChild(fragments[j].body);
      sections[j].querySelector(".empty-note").className =
        fragments[j].empty ? "empty-note is-visible" : "empty-note";
    }
    displayedText = text;
    tables.hidden = false;
  }

  function load() {
    if (refresh.disabled || document.hidden) return;
    refresh.disabled = true;
    if (displayedText === null) setStatus("Carregando IBMs…", "working");
    var request = new XMLHttpRequest();

    function failed() {
      setStatus(displayedText === null
        ? "Lista indisponível. Toque em Atualizar para tentar de novo."
        : "Falha na atualização. Exibindo a última lista carregada.", "error");
    }

    request.open("GET", "./ibms.json?t=" + Date.now(), true);
    request.timeout = 12000;
    request.onload = function () {
      try {
        if (request.status !== 200) {
          failed();
          return;
        }
        showData(request.responseText);
        setStatus("Dados publicados");
        try { localStorage.setItem(cacheKey, request.responseText); } catch (error) {}
      } catch (error) {
        failed();
      }
    };
    request.onerror = request.ontimeout = failed;
    request.onloadend = function () { refresh.disabled = false; };
    request.send();
  }

  try {
    var cached = localStorage.getItem(cacheKey);
    if (cached) {
      showData(cached);
      setStatus("Exibindo a última lista carregada.", "working");
    }
  } catch (error) {}
  refresh.addEventListener("click", load);
  document.addEventListener("visibilitychange", load);
  window.addEventListener("online", load);
  setInterval(load, 5 * 60 * 1000);
  load();
})();

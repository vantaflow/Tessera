// Recherche dans la référence : filtre l'index des membres au fil de la saisie.
(function () {
  const input = document.getElementById('search');
  const list = document.getElementById('results');
  if (!input || !list) {
    return;
  }

  let index = null;

  function load() {
    if (index) {
      return Promise.resolve(index);
    }
    return fetch('search-index.json')
      .then(function (response) { return response.json(); })
      .then(function (data) { index = data; return data; });
  }

  function item(entry) {
    const li = document.createElement('li');
    const link = document.createElement('a');
    link.href = entry.u;
    link.textContent = entry.n;
    li.appendChild(link);
    if (entry.s) {
      const text = document.createElement('p');
      text.textContent = entry.s;
      li.appendChild(text);
    }
    return li;
  }

  function show(entries, query) {
    list.replaceChildren();
    if (!query) {
      list.hidden = true;
      return;
    }
    const words = query.toLowerCase().split(/\s+/).filter(Boolean);
    const found = entries.filter(function (entry) {
      const text = (entry.n + ' ' + entry.s).toLowerCase();
      return words.every(function (word) { return text.includes(word); });
    }).slice(0, 30);

    if (found.length === 0) {
      const empty = document.createElement('li');
      empty.className = 'empty';
      empty.textContent = 'No class or method matches “' + query + '”.';
      list.appendChild(empty);
    } else {
      found.forEach(function (entry) { list.appendChild(item(entry)); });
    }
    list.hidden = false;
  }

  input.addEventListener('input', function () {
    const query = input.value.trim();
    load().then(function (entries) { show(entries, query); }).catch(function () {
      list.replaceChildren();
      const failed = document.createElement('li');
      failed.className = 'empty';
      failed.textContent = 'The search index could not be loaded. Reload the page to try again.';
      list.appendChild(failed);
      list.hidden = false;
    });
  });
})();

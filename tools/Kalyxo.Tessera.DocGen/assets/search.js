// Recherche dans la référence : filtre l'index des membres au fil de la saisie.
(function () {
  const input = document.getElementById('search');
  const list = document.getElementById('results');
  if (!input || !list) {
    return;
  }

  const browse = document.getElementById('browse');
  const root = input.dataset.root || '';
  const french = document.documentElement.lang === 'fr';
  const words = french
    ? { none: 'Rien ne correspond à « % ». Essayez un mot plus court, en anglais, comme « currency ».', failed: 'La recherche n’a pas pu se charger. Rechargez la page.' }
    : { none: 'Nothing matches “%”. Try a shorter word, such as “currency”.', failed: 'The search could not be loaded. Reload the page.' };

  let index = null;

  function load() {
    if (index) {
      return Promise.resolve(index);
    }
    return fetch(root + 'search-index.json')
      .then(function (response) { return response.json(); })
      .then(function (data) { index = data; return data; });
  }

  function item(entry) {
    const li = document.createElement('li');
    const link = document.createElement('a');
    link.href = root + entry.u;
    link.className = 'mono';
    link.textContent = entry.n;
    li.appendChild(link);
    if (entry.s) {
      const text = document.createElement('p');
      text.textContent = entry.s;
      li.appendChild(text);
    }
    return li;
  }

  function message(text) {
    const p = document.createElement('p');
    p.textContent = text;
    list.replaceChildren(p);
  }

  function show(entries, query) {
    list.hidden = !query;
    if (browse) {
      browse.hidden = Boolean(query);
    }
    const parts = query.toLowerCase().split(/\s+/).filter(Boolean);
    const found = entries.filter(function (entry) {
      const text = (entry.n + ' ' + entry.s).toLowerCase();
      return parts.every(function (part) { return text.includes(part); });
    }).slice(0, 30);

    if (found.length === 0) {
      message(words.none.replace('%', query));
      return;
    }
    const ul = document.createElement('ul');
    ul.className = 'results';
    found.forEach(function (entry) { ul.appendChild(item(entry)); });
    list.replaceChildren(ul);
  }

  input.addEventListener('input', function () {
    load().then(function (entries) { show(entries, input.value.trim()); }).catch(function () {
      message(words.failed);
      list.hidden = false;
    });
  });
})();

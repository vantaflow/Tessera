// Joue le parcours de l'espace client dans un vrai Chrome, sans bibliothèque : un client de test n'applique ni la politique
// de sécurité, ni l'en-tête Origin, ni les règles des cookies, et pourrait dire « tout va bien » d'une page inutilisable.
// Usage : node essayer-navigateur.mjs <programme tessera> <programme Chrome> [dossier des captures]
import { spawn } from 'node:child_process';
import { createServer } from 'node:http';
import { mkdtempSync, rmSync, writeFileSync, mkdirSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

const [tessera, chrome, captures] = process.argv.slice(2);
const base = 'http://localhost:8898', mailPort = 8893, debugPort = 9333;
const dossier = mkdtempSync(join(tmpdir(), 'tessera-navigateur-'));
const pause = ms => new Promise(r => setTimeout(r, ms));
const enfants = [];
const mails = [];

function verifier(quoi, vrai, detail = '') {
  if (!vrai) throw new Error(`ÉCHEC : ${quoi} ${detail}`);
  console.log(`ok : ${quoi}`);
}

async function attendre(quoi, essai, ms = 15000) {
  const fin = Date.now() + ms;
  for (;;) {
    const v = await essai().catch(() => null);
    if (v) return v;
    if (Date.now() > fin) throw new Error(`Trop long : ${quoi}`);
    await pause(100);
  }
}

// Doublure du service d'envoi
const poste = createServer((req, res) => {
  let corps = '';
  req.on('data', d => { corps += d; });
  req.on('end', () => { mails.push({ cle: req.headers.authorization, ...JSON.parse(corps) }); res.writeHead(200).end('{}'); });
}).listen(mailPort, '127.0.0.1');

function lancer(programme, args, env = {}) {
  const enfant = spawn(programme, args, { env: { ...process.env, ...env }, stdio: ['ignore', 'pipe', 'pipe'] });
  enfant.sortie = '';
  enfant.stdout.on('data', d => { enfant.sortie += d; });
  enfant.stderr.on('data', d => { enfant.sortie += d; });
  enfants.push(enfant);
  return enfant;
}

class Page {
  static async ouvrir() {
    const cible = await attendre('Chrome', async () => (await (await fetch(`http://127.0.0.1:${debugPort}/json`)).json()).find(c => c.type === 'page'), 30000);
    const page = new Page();
    page.ws = new WebSocket(cible.webSocketDebuggerUrl);
    page.suite = 0; page.attentes = new Map(); page.plaintes = [];
    await new Promise((ok, non) => { page.ws.onopen = ok; page.ws.onerror = non; });
    page.ws.onmessage = ({ data }) => {
      const m = JSON.parse(data);
      if (m.id) { page.attentes.get(m.id)?.(m); page.attentes.delete(m.id); }
      if (m.method === 'Log.entryAdded') page.plaintes.push(m.params.entry.text);
    };
    await page.cdp('Page.enable'); await page.cdp('Log.enable'); await page.cdp('Runtime.enable');
    return page;
  }

  cdp(method, params = {}) {
    const id = ++this.suite;
    this.ws.send(JSON.stringify({ id, method, params }));
    return new Promise((ok, non) => this.attentes.set(id, m => (m.error ? non(new Error(m.error.message)) : ok(m.result))));
  }

  async js(expression) {
    const r = await this.cdp('Runtime.evaluate', { expression, returnByValue: true });
    if (r.exceptionDetails) throw new Error(r.exceptionDetails.exception?.description ?? expression);
    return r.result.value;
  }

  // Un repère posé dans la page disparaît quand la suivante arrive : on sait qu'elle a vraiment changé
  async naviguer(geste) {
    await this.js('window.avant = true');
    await geste();
    await attendre('page suivante', async () => await this.js("window.avant === undefined && document.readyState === 'complete'"));
  }

  aller(url) { return this.naviguer(() => this.cdp('Page.navigate', { url })); }
  cliquer(selecteur) { return this.naviguer(() => this.js(`document.querySelector(${JSON.stringify(selecteur)}).click()`)); }
  titre() { return this.js("document.querySelector('h1').textContent"); }
  texte() { return this.js('document.body.innerText'); }

  async ecrire(selecteur, texte) {
    await this.js(`document.querySelector(${JSON.stringify(selecteur)}).focus()`);
    await this.cdp('Input.insertText', { text: texte });
  }

  async photo(nom, largeur = 1280, hauteur = 1200) {
    if (!captures) return;
    await this.cdp('Emulation.setDeviceMetricsOverride', { width: largeur, height: hauteur, deviceScaleFactor: 1, mobile: false });
    const { data } = await this.cdp('Page.captureScreenshot', { format: 'png' });
    mkdirSync(captures, { recursive: true });
    writeFileSync(join(captures, nom + '.png'), Buffer.from(data, 'base64'));
  }
}

try {
  const service = lancer(tessera, [], {
    TESSERA_DATA: dossier, TESSERA_URL: base, TESSERA_PUBLIC_URL: base, TESSERA_INSCRIPTIONS: 'ouvertes',
    TESSERA_MAIL_URL: `http://127.0.0.1:${mailPort}/`, RESEND_API_KEY: 're_essai',
  });
  await attendre('service', async () => (await fetch(base + '/health')).ok);
  lancer(chrome, ['--headless=new', '--disable-gpu', '--no-first-run', '--no-sandbox', '--lang=fr', `--remote-debugging-port=${debugPort}`, `--user-data-dir=${join(dossier, 'chrome')}`, 'about:blank']);
  const page = await Page.ouvrir();

  await page.aller(base + '/compte?lang=fr');
  await page.photo('connexion', 1280, 760);
  await page.ecrire('#email', 'awa@exemple');
  await page.cliquer('form button');
  verifier('une adresse incomplète est expliquée', (await page.texte()).includes('n’est pas complète'));
  await page.photo('adresse-fausse', 1280, 760);
  await page.js("document.querySelector('#email').value = ''");
  await page.ecrire('#email', 'Awa@Exemple.com');
  await page.cliquer('form button');
  verifier('le lien est annoncé', (await page.titre()) === 'Regardez vos e-mails');
  await page.photo('lien-envoye', 1280, 640);

  const mail = await attendre('e-mail', async () => mails[0]);
  verifier('le message part au bon destinataire, avec la clé', mail.to[0] === 'awa@exemple.com' && mail.cle === 'Bearer re_essai');
  if (captures) writeFileSync(join(captures, 'email.html'), mail.html);
  const lien = mail.html.match(/href="([^"]+jeton=[^"]+)"/)[1].replaceAll('&amp;', '&');
  await page.aller(lien);
  verifier('le lien montre à qui est le compte', (await page.texte()).includes('awa@exemple.com'));
  await page.photo('bouton', 1280, 640);
  await page.cliquer('form button');
  verifier('le bouton connecte', (await page.titre()) === 'Mon compte', await page.titre());
  verifier('la session ne se lit pas depuis la page', (await page.js('document.cookie')) === '');
  await page.photo('vide', 1280, 1050);

  await page.ecrire('#nom', 'Boutique en ligne');
  await page.cliquer('form.new button');
  const cle = await page.js("document.querySelector('.secret').textContent");
  verifier('la clé est montrée une fois', /^tsk_[A-Za-z0-9_-]{43}$/.test(cle));
  await page.photo('cle', 1280, 900);
  await page.naviguer(() => page.cdp('Page.reload'));
  verifier('recharger la page ne crée pas une seconde clé', (await page.titre()) === 'Cette clé est déjà créée', await page.titre());
  const appel = await fetch(base + '/v1/countries/MA', { headers: { Authorization: 'Bearer ' + cle } });
  verifier('la clé marche, et le quota est annoncé', appel.ok && appel.headers.get('quota-remaining') === '999');

  await page.aller(base + '/compte?lang=fr');
  verifier('l’appel est compté', (await page.texte()).includes('1 appel sur 1'), await page.texte());
  await page.photo('espace', 1280, 1150);
  await page.photo('espace-mobile', 390, 1500);
  verifier('rien ne déborde sur un téléphone', await page.js('document.documentElement.scrollWidth <= innerWidth'));
  await page.cliquer('.keys a');
  await page.photo('revoquer', 1280, 640);
  await page.cliquer('.btn.stop');
  verifier('la clé est révoquée', (await page.texte()).includes('révoquée le'));
  verifier('elle ne marche plus', (await fetch(base + '/v1/countries/MA', { headers: { Authorization: 'Bearer ' + cle } })).status === 401);

  await page.aller(lien);
  verifier('le lien ne sert qu’une fois', (await page.titre()) === 'Ce lien ne marche plus');
  await page.photo('lien-fini', 1280, 560);

  // Un autre site qui poste vers l'espace client, avec les cookies du visiteur
  await page.aller(`data:text/html,<form method=post action="${base}/compte/deconnexion?lang=fr"><button>x</button></form><h1>x</h1>`);
  await page.cliquer('button');
  verifier('un autre site ne peut rien faire', (await page.titre()) === 'Demande refusée', await page.titre());
  await page.aller(base + '/compte/donnees?lang=fr');
  await page.photo('donnees', 1280, 1200);

  await page.aller(base + '/compte/supprimer?lang=fr');
  verifier('la session tient toujours', (await page.titre()) === 'Supprimer votre compte ?');
  await page.photo('supprimer', 1280, 760);
  await page.ecrire('#email', 'awa@exemple.com');
  await page.cliquer('.btn.stop');
  verifier('le compte est supprimé', (await page.titre()) === 'Votre compte est supprimé');
  await page.aller(base + '/compte?lang=fr');
  verifier('et la session avec lui', (await page.titre()) === 'Se connecter');

  const blocages = page.plaintes.filter(p => /Content Security Policy|Refused/i.test(p));
  verifier('le navigateur n’a rien bloqué', blocages.length === 0, blocages.join('\n'));
  verifier('aucune adresse dans les journaux', !/exemple|jeton=/.test(service.sortie), service.sortie);
  console.log('Parcours dans un vrai navigateur : tout est passé.');
} catch (e) {
  console.error(e.message);
  process.exitCode = 1;
} finally {
  poste.close();
  for (const enfant of enfants) enfant.kill();
  await pause(500);
  rmSync(dossier, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
  process.exit();
}

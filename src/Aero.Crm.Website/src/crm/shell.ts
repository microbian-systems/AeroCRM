import { connected, demoDay, type Stage } from './model';
import { commit, currentOwner, findPerson, members, ownerName, peopleSearchText, signOut, workspace } from './workspace-store';
import { escapeHtml, hrefFor } from './markup';

const editor = document.querySelector<HTMLDialogElement>('#workspace-editor')!;
const search = document.querySelector<HTMLDialogElement>('#workspace-search')!;
const info = document.querySelector<HTMLDialogElement>('#workspace-information')!;
const queryInput = search.querySelector<HTMLInputElement>('[data-global-query]')!;
const searchTitle = search.querySelector<HTMLElement>('[data-search-title]')!;
const searchResults = search.querySelector<HTMLElement>('[data-search-results]')!;
const nav = document.querySelector<HTMLElement>('#workspace-nav')!;
const mobileToggle = document.querySelector<HTMLButtonElement>('[data-menu-toggle]')!;

const titles = { 'follow-up': 'New follow-up', contact: 'New contact', deal: 'New opportunity', activity: 'Log note' };
let activityKind: 'Note' | 'Call' = 'Note';
let activityPersonId = '';
let searchMode: 'all' | 'companies' = 'all';

function showEditor(kind: string, personId: string, action: string) {
  const form = Array.from(editor.querySelectorAll<HTMLFormElement>('form')).find(item => item.dataset.editorForm === kind);
  if (!form) return;

  for (const item of editor.querySelectorAll('form')) item.hidden = item !== form;
  form.reset();
  const dueDate = form.querySelector<HTMLInputElement>('input[name="due"]');
  if (dueDate) dueDate.value = demoDay;
  const ownerSelect = form.querySelector<HTMLSelectElement>('select[name="owner"]');
  if (ownerSelect) {
    ownerSelect.replaceChildren(...members.map(member => new Option(member.name, member.id)));
    ownerSelect.value = currentOwner;
  }
  const contactSelect = form.querySelector<HTMLSelectElement>('select[name="personId"]');
  if (contactSelect) {
    contactSelect.replaceChildren(...workspace.people.map(person => new Option(person.name + ' · ' + person.company, person.id)));
    if (findPerson(personId)) contactSelect.value = personId;
  }

  let title = titles[kind as keyof typeof titles];
  if (kind === 'activity') {
    const person = findPerson(personId);
    if (!person) return;
    activityPersonId = person.id;
    activityKind = action === 'call' ? 'Call' : 'Note';
    title = 'Log ' + activityKind.toLowerCase();
    form.querySelector('[data-activity-contact]')!.textContent = person.name + ' · ' + person.company;
    form.querySelector('[data-activity-label]')!.textContent = activityKind === 'Call' ? 'Call notes' : 'Note';
  }

  editor.querySelector('h2')!.textContent = title;
  editor.showModal();
  form.querySelector<HTMLElement>('input, textarea')?.focus();
}

editor.addEventListener('input', event => {
  if (event.target instanceof HTMLInputElement || event.target instanceof HTMLTextAreaElement) {
    event.target.setCustomValidity('');
  }
});

editor.addEventListener('submit', async event => {
  if (!(event.target instanceof HTMLFormElement)) return;
  event.preventDefault();

  const form = event.target;
  for (const input of form.querySelectorAll<HTMLInputElement | HTMLTextAreaElement>('input[required], textarea[required]')) {
    if (!input.value.trim()) {
      input.setCustomValidity('Enter a value.');
      input.reportValidity();
      return;
    }
  }

  const data = new FormData(form);
  const field = (name: string) => String(data.get(name) ?? '').trim();
  const id = crypto.randomUUID();
  const owner = field('owner');
  const personId = field('personId');
  const title = field('title');
  const due = field('due');
  const submit = form.querySelector<HTMLButtonElement>('[type="submit"]')!;
  if (submit.disabled) return;
  submit.disabled = true;

  try {
    let saved = false;
    switch (form.dataset.editorForm) {
      case 'follow-up':
        saved = await commit('follow-ups', { personId, title, due, ownerId: owner }, () => {
          workspace.followUps.push({ id, personId, title, due, owner, done: false });
        }, 'Follow-up added.');
        break;
      case 'contact': {
        const contact = { name: field('name'), company: field('company'), role: field('role'), email: field('email') };
        saved = await commit('contacts', { ...contact, ownerId: owner }, () => {
          workspace.people.push({ id, ...contact, owner });
          return id;
        }, 'Contact added.', createdId => {
          if (createdId) document.dispatchEvent(new CustomEvent('crm:contact-added', { detail: createdId }));
        });
        break;
      }
      case 'activity': {
        const activity = { personId: activityPersonId, kind: activityKind, text: field('text') };
        saved = await commit('activities', activity, () => {
          workspace.activities.unshift({ id, ...activity, date: demoDay, author: ownerName(currentOwner) });
        }, activityKind === 'Call' ? 'Call logged.' : 'Note added.');
        break;
      }
      case 'deal': {
        const deal = { personId, title, due, amount: Number(field('amount')), stage: field('stage') as Stage, next: field('next') };
        saved = await commit('opportunities', { ...deal, ownerId: owner }, () => {
          workspace.deals.push({ id, ...deal, owner });
        }, 'Opportunity added.');
        break;
      }
    }
    if (saved) editor.close();
  } finally {
    submit.disabled = false;
  }
});

function renderSearch() {
  const query = queryInput.value.trim().toLowerCase();
  const matches = searchMode === 'companies'
    ? [...new Set(workspace.people.map(person => person.company))].sort().filter(name => name.toLowerCase().includes(query))
        .map(name => ({ title: name, detail: 'Company', href: hrefFor('people', 'company', name) }))
    : [
        ...workspace.people.filter(person => peopleSearchText(person).includes(query))
          .map(person => ({ title: person.name, detail: person.company, href: hrefFor('people', 'contact', person.id) })),
        ...workspace.deals.filter(deal => (deal.title + ' ' + (findPerson(deal.personId)?.company ?? '')).toLowerCase().includes(query))
          .map(deal => ({ title: deal.title, detail: 'Opportunity · ' + deal.stage, href: hrefFor('pipeline', 'deal', deal.id) })),
      ];
  searchResults.innerHTML = matches.length
    ? matches.slice(0, 15).map(result => `<li><a href="${result.href}"><strong>${escapeHtml(result.title)}</strong><span>${escapeHtml(result.detail)}</span></a></li>`).join('')
    : '<li class="empty">No matches.</li>';
}

function showSearch(mode: 'all' | 'companies') {
  searchMode = mode;
  searchTitle.textContent = mode === 'companies' ? 'Find a company' : 'Search workspace';
  queryInput.placeholder = mode === 'companies' ? 'Company name' : 'Name, company, or opportunity';
  queryInput.value = '';
  if (!search.open) search.showModal();
  renderSearch();
  queryInput.focus();
}

function closeMobileMenu() {
  nav.classList.remove('menu-open');
  mobileToggle.setAttribute('aria-expanded', 'false');
}

queryInput.addEventListener('input', renderSearch);
if (/Mac|iPhone|iPad/.test(navigator.userAgent)) document.querySelector('[data-search-shortcut]')!.textContent = '⌘K';

document.addEventListener('keydown', event => {
  if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k' && !editor.open && !info.open) {
    event.preventDefault();
    showSearch('all');
  }
  if (event.key === 'Escape' && nav.classList.contains('menu-open')) {
    closeMobileMenu();
    mobileToggle.focus();
  }
});

document.addEventListener('click', event => {
  if (!(event.target instanceof Element)) return;
  const button = event.target.closest<HTMLButtonElement>('button');
  if (!button) return;
  if (button.hasAttribute('data-sign-out')) {
    void signOut();
  } else if (button.hasAttribute('data-close-dialog')) {
    button.closest('dialog')?.close();
  } else if (button.dataset.editor) {
    showEditor(button.dataset.editor, button.dataset.personId ?? '', button.dataset.activityKind ?? '');
  } else if (button.dataset.openSearch) {
    if (nav.classList.contains('menu-open')) {
      closeMobileMenu();
      mobileToggle.focus();
    }
    showSearch(button.dataset.openSearch === 'companies' ? 'companies' : 'all');
  } else if (button.dataset.information) {
    const assistant = button.dataset.information === 'assistant';
    info.querySelector('[data-information-title]')!.textContent = assistant ? 'Ask AeroCRM' : 'Workspace settings';
    info.querySelector('[data-information-description]')!.textContent = assistant
      ? 'The assistant becomes available when AeroCRM is connected to your workspace.'
      : connected ? 'AeroCMS manages workspace membership and sign-in.' : 'Northstar Studio is a sample workspace. Preview changes are stored in this browser.';
    if (nav.classList.contains('menu-open')) {
      closeMobileMenu();
      mobileToggle.focus();
    }
    info.showModal();
  } else if (button.hasAttribute('data-menu-toggle')) {
    const opened = nav.classList.toggle('menu-open');
    button.setAttribute('aria-expanded', String(opened));
    if (opened) nav.querySelector<HTMLAnchorElement>('nav a')?.focus();
  }
});

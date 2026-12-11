import { displayDate, currency } from './model';
import { commit, currentOwner, findPerson, nextFollowUp, ownerName, peopleSearchText, personActivities, workspace } from './workspace-store';
import { dueBadge, escapeHtml, hrefFor } from './markup';

const page = document.querySelector<HTMLElement>('[data-people-page]')!;
const search = page.querySelector<HTMLInputElement>('[data-people-search]')!;
const owner = page.querySelector<HTMLSelectElement>('[data-people-owner]')!;
const rows = page.querySelector<HTMLElement>('[data-people-results]')!;
const panel = page.querySelector<HTMLElement>('[data-person-panel]')!;
const count = page.querySelector<HTMLElement>('[data-people-count]')!;
const empty = page.querySelector<HTMLElement>('[data-people-empty]')!;
const mobile = matchMedia('(max-width: 760px)');
const params = new URLSearchParams(location.search);
let selected = params.get('contact') ?? (mobile.matches ? '' : 'clara');
let opened = Boolean(selected);
let view = 'all';
search.value = params.get('company') ?? '';

function renderPanel() {
  const person = opened ? findPerson(selected) : undefined;
  panel.hidden = !person;
  page.classList.toggle('contact-open', Boolean(person));
  if (!person) {
    panel.replaceChildren();
    return;
  }

  const id = escapeHtml(person.id);
  const next = nextFollowUp(person.id);
  const activity = personActivities(person.id);
  const deals = workspace.deals.filter(deal => deal.personId === person.id);

  panel.innerHTML = `<header class="contact-header">
    <div><h2 tabindex="-1" data-contact-title>${escapeHtml(person.name)}</h2>
      <p class="muted">${escapeHtml([person.role, person.company].filter(Boolean).join(' · '))}</p>
      ${person.email ? `<a href="mailto:${encodeURIComponent(person.email).replace('%40', '@')}">${escapeHtml(person.email)}</a>` : ''}
    </div>
    <button type="button" class="icon-button" aria-label="Close contact details" data-close-contact>×</button>
  </header>
  <div class="contact-actions">
    <button type="button" class="button" data-editor="activity" data-person-id="${id}">Log note</button>
    <button type="button" class="button" data-editor="activity" data-person-id="${id}" data-activity-kind="call">Log call</button>
    <button type="button" class="button" data-editor="follow-up" data-person-id="${id}">Schedule follow-up</button>
  </div>
  <div class="contact-body">
    <section class="contact-next">
      <div class="section-line"><h3>Next follow-up</h3>${next ? dueBadge(next.due) : ''}</div>
      ${next ? `<p class="next-title">${escapeHtml(next.title)}</p>
        <div class="next-footer"><span class="muted">Owner · ${escapeHtml(ownerName(next.owner))}</span>
        <button type="button" class="text-button" data-complete-contact-task="${escapeHtml(next.id)}">Mark done</button></div>`
        : '<p class="muted">No open follow-up.</p>'}
    </section>
    <section class="record-links">
      <h3>Linked records</h3>
      <div class="link-list">
        <a href="${hrefFor('people', 'company', person.company)}"><span><strong>${escapeHtml(person.company)}</strong><small>Company contacts</small></span><span aria-hidden="true">›</span></a>
        ${deals.map(deal => `<a href="${hrefFor('pipeline', 'deal', deal.id)}"><span><strong>${escapeHtml(deal.title)}</strong>
          <small>${deal.stage} · ${currency(deal.amount)}</small></span><span aria-hidden="true">›</span></a>`).join('')}
      </div>
    </section>
    <section class="contact-timeline"><h3>Timeline</h3>
      ${activity.length ? `<ol>${activity.map(item => `<li>
        <div class="timeline-label">${item.kind} · <time datetime="${item.date}">${displayDate(item.date)}</time> · ${escapeHtml(item.author)}</div>
        <p>${escapeHtml(item.text)}</p></li>`).join('')}</ol>` : '<p class="muted">No activity recorded yet.</p>'}
    </section>
  </div>`;
}

function render() {
  const query = search.value.trim().toLowerCase();
  const filtered = workspace.people.filter(person => peopleSearchText(person).includes(query) &&
    (!owner.value || person.owner === owner.value) &&
    (view !== 'mine' || person.owner === currentOwner) &&
    (view !== 'follow-up' || nextFollowUp(person.id)));

  if (!filtered.some(person => person.id === selected)) selected = filtered[0]?.id ?? '';
  count.textContent = filtered.length + (filtered.length === 1 ? ' contact' : ' contacts');
  empty.hidden = filtered.length > 0;
  rows.innerHTML = filtered.map(person => {
    const next = nextFollowUp(person.id);
    const pressed = opened && selected === person.id;
    return `<tr${pressed ? ' class="selected"' : ''}>
      <th scope="row"><button class="contact-link" type="button" data-contact="${escapeHtml(person.id)}" aria-pressed="${pressed}">
        <strong>${escapeHtml(person.name)}</strong>${person.role ? `<span>${escapeHtml(person.role)}</span>` : ''}
      </button></th>
      <td class="person-company">${escapeHtml(person.company)}</td>
      <td class="person-owner">${escapeHtml(ownerName(person.owner))}</td>
      <td>${next ? dueBadge(next.due) : '<span class="muted">No follow-up</span>'}</td>
    </tr>`;
  }).join('');
  for (const item of page.querySelectorAll<HTMLButtonElement>('[data-people-view]')) {
    item.setAttribute('aria-pressed', String(item.dataset.peopleView === view));
  }
  renderPanel();
}

function focusSelected() {
  rows.querySelector<HTMLButtonElement>(`[data-contact="${CSS.escape(selected)}"]`)?.focus();
}

function closePanel() {
  opened = false;
  render();
  focusSelected();
}

page.addEventListener('click', async event => {
  const button = (event.target as Element).closest<HTMLButtonElement>('button');
  if (button?.dataset.peopleView) {
    view = button.dataset.peopleView;
    render();
  } else if (button?.dataset.contact) {
    selected = button.dataset.contact;
    opened = true;
    render();
    if (mobile.matches) panel.querySelector<HTMLElement>('[data-contact-title]')?.focus();
    else focusSelected();
  } else if (button?.hasAttribute('data-close-contact')) {
    closePanel();
  } else if (button?.dataset.completeContactTask) {
    const task = workspace.followUps.find(item => item.id === button.dataset.completeContactTask);
    if (!task) return;
    button.disabled = true;
    await commit('follow-ups/' + encodeURIComponent(task.id) + '/complete', {}, () => {
      task.done = true;
    }, 'Completed ' + task.title + '.');
    button.disabled = false;
    panel.querySelector<HTMLElement>('[data-contact-title]')?.focus();
  }
});

panel.addEventListener('keydown', event => {
  if (event.key === 'Escape' && !document.querySelector('dialog[open]')) closePanel();
});
search.addEventListener('input', render);
owner.addEventListener('change', render);
document.addEventListener('crm:change', render);
document.addEventListener('crm:contact-added', event => {
  selected = (event as CustomEvent<string>).detail;
  opened = true;
  search.value = '';
  owner.value = '';
  view = 'all';
});
render();

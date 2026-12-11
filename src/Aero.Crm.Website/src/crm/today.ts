import { dueLabel, displayDate, demoDay, currency, type FollowUp } from './model';
import { commit, currentOwner, findPerson, ownerName, personActivities, workspace } from './workspace-store';
import { dueBadge, escapeHtml, hrefFor } from './markup';

const page = document.querySelector<HTMLElement>('[data-today-page]')!;
const groupList = page.querySelector<HTMLElement>('[data-task-groups]')!;
const detail = page.querySelector<HTMLElement>('[data-task-context]')!;
const count = page.querySelector<HTMLElement>('[data-task-count]')!;
const empty = page.querySelector<HTMLElement>('[data-tasks-empty]')!;
const activityList = page.querySelector<HTMLElement>('[data-recent-activity]')!;
const scopeButtons = page.querySelectorAll<HTMLButtonElement>('[data-scope]');
const navItems = document.querySelectorAll<HTMLAnchorElement>('[data-nav-page="today"], [data-nav-page="follow-ups"]');
const followUpsEntry = new URLSearchParams(location.search).get('scope') === 'team';
const mobile = matchMedia('(max-width: 760px)');

let scope = followUpsEntry ? 'team' : 'mine';
let selected = mobile.matches ? '' : 'integration';
let showContext = !mobile.matches;

function taskRow(task: FollowUp) {
  const person = findPerson(task.personId);
  const active = task.id === selected && showContext;
  return `<li class="task-row${active ? ' selected' : ''}">
    <input type="checkbox" data-complete="${escapeHtml(task.id)}" aria-label="Complete ${escapeHtml(task.title)}">
    <button type="button" class="task-link" data-task="${escapeHtml(task.id)}" aria-pressed="${active}">
      <strong>${escapeHtml(task.title)}</strong>
      <span>${person ? escapeHtml(person.name + ' · ' + person.company) : 'Unlinked follow-up'}</span>
    </button>
    <span class="task-owner">${escapeHtml(ownerName(task.owner))}</span>${dueBadge(task.due)}
  </li>`;
}

function contextFor(task: FollowUp) {
  const person = findPerson(task.personId);
  if (!person) return '';
  const activity = personActivities(person.id)[0];
  const deal = workspace.deals.find(item => item.followUpId === task.id) ?? workspace.deals.find(item => item.personId === person.id);
  return `<div class="context-heading">
      <div><h2 tabindex="-1" data-context-title>${escapeHtml(person.name)}</h2>
      <p class="muted">${escapeHtml([person.role, person.company].filter(Boolean).join(' · '))}</p></div>
      <button class="icon-button mobile-context-close" type="button" data-close-task aria-label="Close follow-up details">×</button>
    </div>
    ${person.summary ? `<section class="context-section"><h3>Relationship summary</h3><p>${escapeHtml(person.summary)}</p></section>` : ''}
    <section class="context-section"><h3>Follow-up</h3><p><strong>${escapeHtml(task.title)}</strong></p>
      <p class="muted">${escapeHtml(ownerName(task.owner))} · ${dueLabel(task.due)}</p></section>
    <section class="context-section">
      <div class="section-line"><h3>Most recent interaction</h3>${activity ? `<time datetime="${activity.date}">${displayDate(activity.date)}</time>` : ''}</div>
      ${activity ? `<div class="context-card"><strong>${activity.kind} · ${escapeHtml(activity.author)}</strong><p>${escapeHtml(activity.text)}</p></div>`
        : '<p class="muted">No activity recorded yet.</p>'}
    </section>
    ${deal ? `<section class="context-section"><h3>Linked opportunity</h3><a class="context-card linked-deal" href="${hrefFor('pipeline', 'deal', deal.id)}">
      <span><strong>${escapeHtml(deal.title)}</strong><span class="muted">Stage · ${deal.stage}</span></span><strong>${currency(deal.amount)}</strong>
    </a></section>` : ''}
    <div class="context-actions">
      <button class="button primary" type="button" data-editor="activity" data-person-id="${escapeHtml(person.id)}">Log activity</button>
      <a class="button" href="${hrefFor('people', 'contact', person.id)}">Open record</a>
    </div>`;
}

function render() {
  const tasks = workspace.followUps.filter(task => !task.done && (scope === 'team' || task.owner === currentOwner))
    .sort((left, right) => left.due.localeCompare(right.due));
  const active = tasks.find(task => task.id === selected) ?? tasks[0];
  selected = active?.id ?? '';
  count.textContent = tasks.length + ' open';
  empty.hidden = tasks.length > 0;
  for (const item of scopeButtons) item.setAttribute('aria-pressed', String(item.dataset.scope === scope));
  for (const item of navItems) {
    const activeItem = item.dataset.navPage === (followUpsEntry ? 'follow-ups' : 'today');
    if (activeItem) item.setAttribute('aria-current', 'page');
  }

  const groups = [
    { label: 'Overdue', rows: tasks.filter(task => task.due < demoDay) },
    { label: 'Today', rows: tasks.filter(task => task.due === demoDay) },
    { label: 'Upcoming', rows: tasks.filter(task => task.due > demoDay) },
  ];
  groupList.innerHTML = groups.filter(group => group.rows.length).map(group => `<section class="task-group">
    <h3 class="${group.label === 'Overdue' ? 'overdue-heading' : ''}">${group.label}<span>${group.rows.length}</span></h3>
    <ul>${group.rows.map(taskRow).join('')}</ul></section>`).join('');

  detail.innerHTML = active && showContext ? contextFor(active) : '';
  detail.hidden = !detail.innerHTML;
  activityList.innerHTML = [...workspace.activities]
    .sort((left, right) => right.date.localeCompare(left.date)).slice(0, 3).map(activity => {
      const person = findPerson(activity.personId);
      return person ? `<li><a href="${hrefFor('people', 'contact', person.id)}">
        ${activity.kind === 'Call' ? 'Logged a call with' : 'Added a note for'} <strong>${escapeHtml(person.name)}</strong>
        <span class="muted"> · ${escapeHtml(person.company)}</span></a>
        <time datetime="${activity.date}">${displayDate(activity.date)}</time></li>` : '';
    }).join('');
}

page.addEventListener('click', event => {
  const button = (event.target as Element).closest<HTMLButtonElement>('button');
  if (button?.dataset.scope) {
    scope = button.dataset.scope;
    render();
  } else if (button?.dataset.task) {
    selected = button.dataset.task;
    showContext = true;
    render();
    if (mobile.matches) detail.querySelector<HTMLElement>('[data-context-title]')?.focus();
    else groupList.querySelector<HTMLButtonElement>(`[data-task="${CSS.escape(selected)}"]`)?.focus();
  } else if (button?.hasAttribute('data-close-task')) {
    showContext = false;
    render();
    groupList.querySelector<HTMLButtonElement>(`[data-task="${CSS.escape(selected)}"]`)?.focus();
  }
});

groupList.addEventListener('change', async event => {
  const input = event.target;
  if (!(input instanceof HTMLInputElement)) return;
  const task = workspace.followUps.find(item => item.id === input.dataset.complete);
  if (!task) return;
  input.disabled = true;
  const saved = await commit('follow-ups/' + encodeURIComponent(task.id) + '/complete', {}, () => {
    task.done = true;
  }, 'Completed ' + task.title + '.');
  if (!saved) input.checked = false;
  input.disabled = false;
  const next = groupList.querySelector<HTMLInputElement>('[data-complete]');
  (next ?? page.querySelector<HTMLButtonElement>('[data-editor="follow-up"]'))?.focus();
});

document.addEventListener('crm:change', render);
page.querySelector('[data-workspace-date]')!.textContent =
  new Intl.DateTimeFormat('en-US', { weekday: 'long', month: 'long', day: 'numeric', timeZone: 'UTC' })
    .format(new Date(demoDay + 'T00:00:00Z'));
render();

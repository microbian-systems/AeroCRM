# AeroCRM workspace design

The CRM helps people remember what they promised, see who owns the next step, and pick up a conversation without reconstructing it from a spreadsheet or inbox. The desktop concepts use one example throughout. Maya Chen needs to send integration notes to Clara Lindqvist at Kestrel Systems, and the related $24,000 opportunity is in Proposal.

The review screens are in the private [AeroCRM Stitch project](https://stitch.withgoogle.com/projects/17086418576188941588). Open the versions titled **Today (Polished)**, **People (Polished)**, and **Pipeline (Polished)**.

| Screen | Everyday work | Stitch screen ID |
| --- | --- | --- |
| Today | See personal or team follow-ups grouped by overdue, today, and upcoming. Open the selected task's contact context, recent activity, and opportunity without leaving the inbox. | `b492f405d14148748e919f2f44fbbc13` |
| People | Filter contacts by name, company, owner, or follow-up. Keep the list visible while reviewing the next action, logging a note or call, and opening linked records. | `ce0bc59d7eb0458c8b992ab2558923ff` |
| Pipeline | Scan opportunities by stage or switch to a list. Show the amount, owner, full next step, and due date. A named Move action makes stage changes available from the keyboard. | `f3febbc8af1f4533bd73c566834ca915` |

The workflow references were [monday CRM's contacts and pipeline](https://support.monday.com/hc/en-us/articles/4409464697618-Get-started-with-monday-CRM), [Nimble's contact and follow-up workflows](https://support.nimble.com/en/articles/18229415-your-guide-to-managing-contacts-in-nimble), and [Odoo's opportunity activities](https://www.odoo.com/app/crm-features).

## Visual theme and atmosphere

Use a warm, light canvas with flat, thinly outlined surfaces. Compact rows and clear headings make work easy to scan. Use dark indigo for the primary action, active navigation, and selection. Reserve warning colors for time-sensitive states and include a readable label.

| Color | Role |
| --- | --- |
| Warm ivory `#FAF9F6` | Main workspace canvas |
| Recessed warm gray `#F4F3F0` | Navigation rail and subdued surfaces |
| White `#FFFFFF` | Contact drawer, tables, cards, and inputs |
| Near-black `#1A1C1A` | Main text and headings |
| Soft gray-violet `#C8C5D3` | Dividers and outlines |
| Ink indigo `#312E81` and deep indigo `#1A146B` | Primary actions, active navigation, and selection marker |
| Light lavender `#E2DFFF` | Selected rows and current filter accents |
| Pale rose `#FFDAD6` and dark red `#93000A` | Overdue background and label |

## Typography and controls

Use Geist. Screen titles use a compact semibold 28 px with a 34 px line height. Body copy can use 15 px with a 22 px line height, with smaller secondary labels and dates. Let long names, titles, and next steps wrap. Use gently squared corners, hairline rules, and visible keyboard focus. Keep action labels specific, such as **Log note**, **Log call**, and **Schedule follow-up**.

## Layout and interaction

- Use the People screen as the shared shell reference. The desktop rail is 224 px and lists Today, People, Companies, Pipeline, and Follow-ups. Settings sits in the footer. The common header contains search and one Ask AeroCRM control. Use the same AeroCRM mark, user initials treatment, and shortcut label across screens.
- Keep one clear primary page action. Preserve table filters and the selected contact when opening or closing a record on desktop. On narrower screens, use a navigation drawer and a full-width record view. Mobile layouts still need visual review.
- Use a workspace member's permissions to determine available records and actions. In ContractorAI, the government-contracting views keep their existing visual theme and use the shared relationship patterns for vendors, contracting contacts, and solicitation history.
- The Today mockup's detail header needs the selected contact's name and role restored. Use the contact heading from the People concept. The Pipeline illustration shows the board. The list view, Companies, Follow-ups management, and interaction states still need design review.

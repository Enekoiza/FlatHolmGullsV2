export interface BatchGuideStep {
  title: string;
  text: string;
  /** Screenshots of the form, served from the public folder: one per screen width. */
  image: string;
  desktopImage: string;
  /** Has to describe both screenshots. */
  alt: string;
}

export const BATCH_GUIDE_STEPS: BatchGuideStep[] = [
  {
    title: 'Fill in the shared details once',
    text: 'The date, the pin on the map and your name and email apply to every gull in the group.',
    image: '/guide/batch/1-shared-details.webp',
    desktopImage: '/guide/batch/1-shared-details-desktop.webp',
    alt: 'The Several gulls tab, with the date, observer name and email filled in',
  },
  {
    title: 'Add each gull',
    text: 'Give each bird its own ring, colour, species, condition, notes and photos. You can add up to 50.',
    image: '/guide/batch/2-add-gulls.webp',
    desktopImage: '/guide/batch/2-add-gulls-desktop.webp',
    alt: 'A gull card with its ring, species, condition, notes and photos, above the Add another gull button',
  },
  {
    title: 'Check before you send',
    text: 'You will see a summary with the map and every gull. Nothing is saved until you confirm.',
    image: '/guide/batch/3-confirm.webp',
    desktopImage: '/guide/batch/3-confirm-desktop.webp',
    alt: 'The summary window listing the date, the location and each gull, with Cancel and Confirm buttons',
  },
  {
    title: 'Correct only what failed',
    text: 'If any gull fails, the saved ones turn green and the others turn red with the reason: correct or remove them before saving again. Once all are saved, you will see a summary.',
    image: '/guide/batch/4-results.webp',
    desktopImage: '/guide/batch/4-results-desktop.webp',
    alt: 'A saved gull outlined in green above a gull outlined in red with the reason it could not be saved',
  },
];

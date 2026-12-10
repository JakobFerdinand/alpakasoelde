/**
 * Keyboard handling shared by the inline editors of the Abrechnung tables:
 * Enter saves the open editor row, Escape cancels it. While a save request is
 * in flight (`senden`) Enter does nothing.
 */
export const onEditorRowKeydown = (
  event: KeyboardEvent,
  {
    senden,
    speichern,
    abbrechen,
  }: {
    senden: boolean;
    speichern: () => void;
    abbrechen: () => void;
  },
) => {
  if (event.key === 'Enter' && !senden) {
    event.preventDefault();
    speichern();
  } else if (event.key === 'Escape') {
    event.preventDefault();
    abbrechen();
  }
};

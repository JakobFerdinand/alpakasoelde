<script lang="ts">
  import { onDestroy, onMount, tick } from 'svelte';
  import { Editor } from '@tiptap/core';
  import StarterKit from '@tiptap/starter-kit';
  import { Markdown } from '@tiptap/markdown';
  import {
    Bold,
    Check,
    Italic,
    Link2,
    List,
    ListOrdered,
    Redo2,
    Strikethrough,
    Undo2,
    X,
  } from '@lucide/svelte';

  interface Props {
    id: string;
    labelledby: string;
    value?: string;
    disabled?: boolean;
    onchange: (text: string) => void;
  }

  let { id, labelledby, value = '', disabled = false, onchange }: Props = $props();

  let feld: HTMLDivElement;
  let editor: Editor;
  let aktiv = $state({
    fett: false,
    kursiv: false,
    durchgestrichen: false,
    link: false,
    rueck: false,
    vor: false,
  });
  let linkOffen = $state(false);
  let linkUrl = $state('');
  let linkFeld = $state<HTMLInputElement>();
  // Der Server verlangt https-Links; Eingaben ohne Scheme bekommen es vorangestellt.
  let linkGueltig = $derived(/^https?:\/\/[^\s]+$/.test(linkUrl.trim()));

  function aktualisieren() {
    aktiv = {
      fett: editor.isActive('bold'),
      kursiv: editor.isActive('italic'),
      durchgestrichen: editor.isActive('strike'),
      link: editor.isActive('link'),
      rueck: editor.can().undo(),
      vor: editor.can().redo(),
    };
  }

  onMount(() => {
    editor = new Editor({
      element: feld,
      editable: !disabled,
      extensions: [
        StarterKit.configure({
          heading: false,
          blockquote: false,
          code: false,
          codeBlock: false,
          horizontalRule: false,
          underline: false,
          link: { openOnClick: false },
        }),
        Markdown,
      ],
      content: value,
      contentType: 'markdown',
    });
    editor.on('update', () => {
      aktualisieren();
      onchange(editor.getMarkdown());
    });
    editor.on('selectionUpdate', aktualisieren);
  });

  // Externe Änderungen (Seite wechseln, Verlauf übernehmen) landen im Editor;
  // eigene Rückgaben erzeugen denselben Markdown-Text, also keine Schleife.
  $effect(() => {
    if (editor && value !== editor.getMarkdown())
      editor.commands.setContent(value, { contentType: 'markdown' });
  });

  $effect(() => {
    editor?.setEditable(!disabled);
  });

  onDestroy(() => editor?.destroy());

  function linkStarten() {
    if (aktiv.link) {
      editor.chain().focus().unsetLink().run();
      return;
    }
    const vorhanden = editor.getAttributes('link').href as string | undefined;
    linkUrl = vorhanden?.startsWith('https://') ? vorhanden : 'https://';
    linkOffen = true;
    void tick().then(() => linkFeld?.select());
  }

  function linkSichern() {
    let url = linkUrl.trim();
    if (!url.startsWith('https://')) url = `https://${url.replace(/^\w+:\/\//, '')}`;
    linkOffen = false;
    editor.chain().focus().extendMarkRange('link').setLink({ href: url }).run();
  }

  function linkVerwerfen() {
    linkOffen = false;
    editor.commands.focus();
  }
</script>

<div class="werkzeug">
  <button
    type="button"
    class:aktiv={aktiv.fett}
    aria-label="Fett"
    {disabled}
    onclick={() => editor.chain().focus().toggleBold().run()}
  >
    <Bold size={16} />
  </button>
  <button
    type="button"
    class:aktiv={aktiv.kursiv}
    aria-label="Kursiv"
    {disabled}
    onclick={() => editor.chain().focus().toggleItalic().run()}
  >
    <Italic size={16} />
  </button>
  <button
    type="button"
    class:aktiv={aktiv.durchgestrichen}
    aria-label="Durchgestrichen"
    {disabled}
    onclick={() => editor.chain().focus().toggleStrike().run()}
  >
    <Strikethrough size={16} />
  </button>
  <button type="button" class:aktiv={aktiv.link} aria-label="Link" {disabled} onclick={linkStarten}>
    <Link2 size={16} />
  </button>
  <button
    type="button"
    aria-label="Aufzählung"
    {disabled}
    onclick={() => editor.chain().focus().toggleBulletList().run()}
  >
    <List size={16} />
  </button>
  <button
    type="button"
    aria-label="Nummerierung"
    {disabled}
    onclick={() => editor.chain().focus().toggleOrderedList().run()}
  >
    <ListOrdered size={16} />
  </button>
  <button
    type="button"
    aria-label="Zurück"
    disabled={disabled || !aktiv.rueck}
    onclick={() => editor.chain().focus().undo().run()}
  >
    <Undo2 size={16} />
  </button>
  <button
    type="button"
    aria-label="Wiederholen"
    disabled={disabled || !aktiv.vor}
    onclick={() => editor.chain().focus().redo().run()}
  >
    <Redo2 size={16} />
  </button>
</div>
{#if linkOffen}
  <!-- without stopPropagation the page marks the draft as changed on every keystroke -->
  <div class="linkdialog">
    <input
      type="url"
      inputmode="url"
      placeholder="https://…"
      aria-label="Internetadresse"
      bind:this={linkFeld}
      bind:value={linkUrl}
      oninput={(e) => e.stopPropagation()}
      onkeydown={(e) => {
        if (e.key === 'Enter') {
          e.preventDefault();
          if (linkGueltig) linkSichern();
        } else if (e.key === 'Escape') linkVerwerfen();
      }}
    />
    <button type="button" aria-label="Link einfügen" disabled={!linkGueltig} onclick={linkSichern}>
      <Check size={16} />
    </button>
    <button type="button" aria-label="Link abbrechen" onclick={linkVerwerfen}>
      <X size={16} />
    </button>
  </div>
{/if}
<div
  class="eingabe"
  bind:this={feld}
  {id}
  role="textbox"
  aria-multiline="true"
  aria-labelledby={labelledby}
></div>

<style>
  .werkzeug {
    display: flex;
    flex-wrap: wrap;
    gap: 0.3rem;
  }
  .werkzeug button {
    display: flex;
    align-items: center;
    border: 1px solid rgba(0, 32, 73, 0.15);
    background: white;
    border-radius: 0.4rem;
    padding: 0.4rem 0.55rem;
    cursor: pointer;
    color: var(--taubenblau);
  }
  .werkzeug button.aktiv {
    outline: 2px solid var(--bluetenhonig);
  }
  .werkzeug button:disabled {
    opacity: 0.55;
    cursor: not-allowed;
  }
  .linkdialog {
    display: flex;
    align-items: stretch;
    gap: 0.3rem;
  }
  .linkdialog input {
    flex: 1;
    min-width: 0;
    padding: 0.4rem 0.6rem;
    border: 1px solid rgba(0, 32, 73, 0.15);
    border-radius: 0.4rem;
    font: inherit;
    background: white;
  }
  .linkdialog button {
    display: flex;
    align-items: center;
    border: 1px solid rgba(0, 32, 73, 0.15);
    background: white;
    border-radius: 0.4rem;
    padding: 0.4rem 0.55rem;
    cursor: pointer;
    color: var(--taubenblau);
  }
  .linkdialog button:disabled {
    opacity: 0.55;
    cursor: not-allowed;
  }
  .eingabe {
    border: 1px solid rgba(0, 32, 73, 0.15);
    border-radius: 0.5rem;
    padding: 0.75rem 0.85rem;
    font-family: inherit;
    font-size: 1rem;
    background-color: var(--schurwolle);
    min-height: 9rem;
    cursor: text;
    overflow-wrap: anywhere;
  }
  .eingabe:focus-within {
    outline: 2px solid var(--taubenblau);
    outline-offset: 1px;
  }
  .eingabe :global(p) {
    margin: 0 0 0.6rem;
  }
  .eingabe :global(p:last-child) {
    margin-bottom: 0;
  }
  .eingabe :global(ul),
  .eingabe :global(ol) {
    margin: 0 0 0.6rem;
    padding-left: 1.4rem;
  }
  .eingabe :global(a) {
    color: var(--taubenblau);
  }
</style>

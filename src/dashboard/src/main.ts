import { mount } from 'svelte';
import App from './App.svelte';
import './styles/global.css';
import { startDesign } from './utils/design';

startDesign();
mount(App, { target: document.getElementById('app')! });

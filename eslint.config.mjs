import js from '@eslint/js';
import stylistic from '@stylistic/eslint-plugin';
import globals from 'globals';

export default [
    { ignores: ['**/bin/', '**/obj/', 'artifacts/'] },
    js.configs.recommended,

    // The code style of jellyfin-web
    stylistic.configs.customize({ indent: 4, semi: true, commaDangle: 'never', braceStyle: '1tbs' }),
    {
        rules: {
            '@stylistic/arrow-parens': ['error', 'as-needed'],
            '@stylistic/operator-linebreak': ['error', 'before', { overrides: { '?': 'after', ':': 'after', '=': 'after' } }],
            '@stylistic/quotes': ['error', 'single', { avoidEscape: true }]
        }
    },

    { files: ['Jellyfin.Plugin.CaptainsWheel/**/*.js'], languageOptions: { globals: globals.browser } },
    { files: ['tests/**/*.mjs'], languageOptions: { globals: globals.node } }
];

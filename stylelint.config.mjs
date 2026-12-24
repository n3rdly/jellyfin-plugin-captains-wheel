export default {
    extends: ['stylelint-config-standard'],
    ignoreFiles: ['**/bin/**', '**/obj/**', 'artifacts/**'],
    rules: {
        // Older browsers need these, and there is no build step that would add them.
        'property-no-vendor-prefix': null,
        'media-feature-range-notation': 'prefix',

        // home.css styles elements of Jellyfin's web client, which has its own names.
        'selector-class-pattern': null
    }
};

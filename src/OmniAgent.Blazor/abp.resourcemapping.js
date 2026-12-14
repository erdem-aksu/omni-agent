module.exports = {
    aliases: {
        "@node_modules": "./node_modules",
        "@wwwroot": "./wwwroot",
        "@libs": "./wwwroot/libs",
        "@resources": "./Resources"
    },
    clean: [
        "@libs",
        "@wwwroot/css",
        "@wwwroot/js",
        "@wwwroot/images",
        "@wwwroot/fonts",
    ],
    mappings: {
        "@resources/css/**/*.*": "@wwwroot/css/",
        "@resources/scss/**/*.*": "@wwwroot/css/",
        "@resources/js/**/*.*": "@wwwroot/js/",
        "@resources/images/**/*.*": "@wwwroot/images/",
        "@resources/fonts/**/*.*": "@wwwroot/fonts/",
        "@node_modules/quill/dist/quill.js": "@libs/quill/",
        "@node_modules/quill/dist/quill.snow.css": "@libs/quill/",
        "@node_modules/material-icons/iconfont/material-icons.css": "@libs/material-icons/",
        "@node_modules/material-icons/iconfont/*.woff2": "@libs/material-icons/",
        "@node_modules/material-icons/iconfont/*.woff": "@libs/material-icons/",
    },
    webpack: {
    },
    tailwind: {
        "@resources/scss/blazor-global-styles.scss": ["@wwwroot/css/", "./tailwind.config.js"],
    }
};
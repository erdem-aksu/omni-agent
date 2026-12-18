"use strict";

let gulp = require("gulp");
let path = require('path');
let fs = require('fs');
const {Transform} = require('stream');
let gulpif = require('gulp-if');
let glob = require('glob');
let micromatch = require('micromatch');
let extendObject = require('extend-object');

const sass = require('gulp-sass')(require('sass'));
let uglify = require('gulp-uglify-es').default;
let cleanCss = require('gulp-clean-css');

let postcss = require("gulp-postcss");
let postscss = require('postcss-scss');
let url = require("postcss-url");
let tailwindcss = require("tailwindcss");

const {watch} = require('gulp');

let investigatedPackagePaths = {};

let rootPath = path.resolve('./');

let resourceMapping;

function shouldNormalizeLineEndings(file) {
    if (!file || !file.path) {
        return false;
    }

    const ext = path.extname(file.path).toLowerCase();
    return ['.js', '.css', '.scss', '.sass', '.less', '.map', '.json', '.html', '.cshtml', '.md', '.txt'].includes(ext);
}

function normalizeCrlf() {
    return new Transform({
        objectMode: true,
        transform(file, _encoding, callback) {
            if (file && file.isBuffer && file.isBuffer() && shouldNormalizeLineEndings(file)) {
                const content = file.contents.toString('utf8');
                const normalized = content.replace(/\r?\n/g, '\r\n');
                if (normalized !== content) {
                    file.contents = Buffer.from(normalized, 'utf8');
                }
            }

            callback(null, file);
        }
    });
}

function replaceAliases(text) {
    if (!resourceMapping.aliases) {
        return text;
    }

    for (let alias in resourceMapping.aliases) {
        if (!resourceMapping.aliases.hasOwnProperty(alias)) {
            continue;
        }

        text = replaceAll(text, alias, resourceMapping.aliases[alias]);
    }

    return text;
}

function replaceAll(text, search, replacement) {
    return text.replace(new RegExp(search, 'g'), replacement);
}

function requireOptional(filePath) {
    //TODO: Implement this using a library instead of try-catch!
    try {
        return require(filePath);
    } catch (e) {
        return undefined;
    }
}

function cleanDirsAndFiles(patterns) {
    const {dirs, files} = findDirsAndFiles(patterns);

    files.forEach(file => {
        try {
            fs.unlinkSync(file);
        } catch (_) {
        }
    });

    dirs.sort((a, b) => a < b ? 1 : -1);

    dirs.forEach(dir => {
        if (fs.readdirSync(dir).length) return;

        try {
            fs.rmdirSync(dir, {});
        } catch (_) {
        }
    });
}

function findDirsAndFiles(patterns) {
    const dirs = [];
    const files = [];

    const list = glob.sync('**/*', {dot: true, posix: true});

    const matches = micromatch(list, normalizeGlob(patterns), {
        dot: true,
    });

    matches.forEach(match => {
        if (!fs.existsSync(match)) return;

        (fs.statSync(match).isDirectory() ? dirs : files).push(match);
    });

    return {dirs, files};
}

function normalizeGlob(patterns) {
    return patterns.map(pattern => {
        const prefix = /\*$/.test(pattern) ? '' : '/**';
        return replaceAliases(pattern).replace(/(!?)\.\//, '$1') + prefix;
    });
}

function normalizeResourceMapping(resourcemapping) {
    let defaultSettings = {
        aliases: {
            "@node_modules": "./node_modules",
            "@libs": "./wwwroot/libs"
        },
        clean: [
            "@libs"
        ]
    };

    extendObject(defaultSettings.aliases, resourcemapping.aliases);
    resourcemapping.aliases = defaultSettings.aliases;

    resourcemapping.clean = resourcemapping.clean || defaultSettings.clean;

    return resourcemapping;
}

function buildResourceMapping(packagePath) {
    if (investigatedPackagePaths[packagePath]) {
        return {};
    }

    investigatedPackagePaths[packagePath] = 'OK';

    let packageJson = requireOptional(path.join(packagePath, 'package.json'));
    let resourcemapping = requireOptional(path.join(packagePath, 'abp.resourcemapping.js')) || {};

    if (packageJson && packageJson.dependencies) {
        let aliases = {};
        let mappings = {};

        for (let dependency in packageJson.dependencies) {
            if (packageJson.dependencies.hasOwnProperty(dependency)) {
                let dependedPackagePath = path.join(rootPath, 'node_modules', dependency);
                let importedResourceMapping = buildResourceMapping(dependedPackagePath);
                extendObject(aliases, importedResourceMapping.aliases);
                extendObject(mappings, importedResourceMapping.mappings);
            }
        }

        extendObject(aliases, resourcemapping.aliases);
        extendObject(mappings, resourcemapping.mappings);

        resourcemapping.aliases = aliases;
        resourcemapping.mappings = mappings;
    }

    return resourcemapping;
}

function postCssUrlOptions() {
    return {
        url: function (asset) {
            // Ignore absolute URLs
            if (asset.url.substring(0, 1) === '/' || asset.url.startsWith("http") || asset.url.startsWith("//")) {
                return asset.url;
            }

            if (resourceMapping.mappings) {
                for (let mapping in resourceMapping.mappings) {
                    if (resourceMapping.mappings.hasOwnProperty(mapping)) {
                        let source = path.join(rootPath, replaceAliases(mapping)).replace(/\\/g, '/');

                        if (micromatch.isMatch(asset.absolutePath.replace(/\\/g, '/'), source, {dot: true})) {
                            return asset.url;
                        }
                    }
                }
            }

            var packageDir = '';
            if (asset.pathname) {
                packageDir = path.join('/', path.dirname(asset.pathname));
                var ignoredPathNames = ['images', 'img', 'fonts', 'font'];
                packageDir = packageDir.replace(/\\/g, '/');
                ignoredPathNames.forEach(function (ignoredPathName) {
                    packageDir = packageDir.replace(new RegExp('/' + ignoredPathName), '');
                });
            }

            var outputFolder = '';

            if (asset.url.match(/\.(png|svg|jpg|gif)$/)) {
                outputFolder = 'images' + packageDir;
            } else if (asset.url.match(/\.(woff|woff2|eot|ttf|otf)[?]{0,1}.*$/)) {
                outputFolder = 'fonts' + packageDir;
            } else {
                // Ignore not recognized assets like data:image etc...
                return asset.url;
            }

            var fileName = path.basename(asset.absolutePath);
            var outputPath = path.join(rootPath, '/wwwroot/' + outputFolder + '/');

            gulp.src(asset.absolutePath.replace(/\\/g, '/'), {encoding: false}).pipe(gulp.dest(outputPath));

            return '/' + outputFolder + '/' + fileName;
        }
    };
}

function getTask(source, destination, minify = false) {
    return gulp.src(source, {encoding: false})
        .pipe(gulpif(function (file) {
            return minify && file.extname.match(/\.(js)$/);
        }, uglify()))
        .pipe(gulpif(function (file) {
            return file.extname.match(/\.(sass|scss)$/);
        }, sass().on('error', sass.logError)))
        .pipe(gulpif(function (file) {
            return file.extname.match(/\.(css|sass|scss)$/);
        }, postcss([url(postCssUrlOptions())])))
        .pipe(gulpif(function (file) {
            return minify && file.extname.match(/\.(css|sass|scss)$/);
        }, cleanCss()))
        .pipe(normalizeCrlf())
        .pipe(gulp.dest(destination))
        .resume();
}

function getTailwindTask(source, destination, configPath = './tailwind.config.js') {
    return gulp.src(source, {encoding: false})
        .pipe(
            gulpif(
                function (file) {
                    return file.extname.match(/\.(sass|scss)$/);
                },
                postcss([tailwindcss(configPath), url(postCssUrlOptions())], {syntax: postscss}),
                postcss([tailwindcss(configPath), url(postCssUrlOptions())])
            )
        )
        .pipe(gulpif(function (file) {
            return file.extname.match(/\.(sass|scss)$/);
        }, sass().on('error', sass.logError)))
        .pipe(normalizeCrlf())
        .pipe(gulp.dest(destination))
        .resume();
}

function waitAll(streams) {
    return Promise.all(streams.map(stream => new Promise((resolve, reject) => {
        stream.on('end', resolve).on('error', reject);
    })));
}

function buildStyles() {
    resourceMapping = normalizeResourceMapping(buildResourceMapping(rootPath));

    let tasks = [];

    if (resourceMapping.mappings) {
        for (let mapping in resourceMapping.mappings) {
            if (resourceMapping.mappings.hasOwnProperty(mapping)) {
                let destination = replaceAliases(resourceMapping.mappings[mapping]);
                let source = replaceAliases(mapping);

                // Only process style-related files
                if (source.includes('css') || source.includes('scss') || source.includes('sass') || source.includes('less')) {
                    tasks.push(getTask(source, destination, false));
                }
            }
        }
    }

    if (resourceMapping.tailwind) {
        for (let mapping in resourceMapping.tailwind) {
            if (resourceMapping.tailwind.hasOwnProperty(mapping)) {
                let tailwindElement = resourceMapping.tailwind[mapping];
                let destinationPath, configPath;

                if (Array.isArray(tailwindElement)) {
                    destinationPath = tailwindElement[0];
                    configPath = tailwindElement[1];
                } else {
                    destinationPath = tailwindElement;
                    configPath = './tailwind.config.js';
                }

                let destination = replaceAliases(destinationPath);
                let source = replaceAliases(mapping);

                tasks.push(getTailwindTask(source, destination, configPath));
            }
        }
    }

    return waitAll(tasks);
}

function watchStyles() {
    resourceMapping = normalizeResourceMapping(buildResourceMapping(rootPath));

    let tasks = [];

    if (resourceMapping.mappings) {
        for (let mapping in resourceMapping.mappings) {
            if (resourceMapping.mappings.hasOwnProperty(mapping)) {
                let destination = replaceAliases(resourceMapping.mappings[mapping]);
                let source = replaceAliases(mapping);

                // Only process style-related files
                if (source.includes('css') || source.includes('scss') || source.includes('sass') || source.includes('less')) {
                    tasks.push(getTask(source, destination, false));

                    let watcher = watch(source);

                    watcher.on('change', function (path, stats) {
                        console.log(`${path} updated`);
                        getTask(source, destination, false);
                    });
                }
            }
        }
    }

    if (resourceMapping.tailwind) {
        for (let mapping in resourceMapping.tailwind) {
            if (resourceMapping.tailwind.hasOwnProperty(mapping)) {
                let tailwindElement = resourceMapping.tailwind[mapping];
                let destinationPath, configPath;

                if (Array.isArray(tailwindElement)) {
                    destinationPath = tailwindElement[0];
                    configPath = tailwindElement[1];
                } else {
                    destinationPath = tailwindElement;
                    configPath = './tailwind.config.js';
                }

                let destination = replaceAliases(destinationPath);
                let source = replaceAliases(mapping);

                tasks.push(getTailwindTask(source, destination, configPath));

                let watcher = watch(source);

                watcher.on('change', function (path, stats) {
                    console.log(`${path} updated`);
                    getTailwindTask(source, destination, configPath);
                });
            }
        }
    }

    return waitAll(tasks);
}

function build() {
    resourceMapping = normalizeResourceMapping(buildResourceMapping(rootPath));

    cleanDirsAndFiles(resourceMapping.clean);

    let tasks = [];

    if (resourceMapping.mappings) {
        for (let mapping in resourceMapping.mappings) {
            if (resourceMapping.mappings.hasOwnProperty(mapping)) {
                let destination = replaceAliases(resourceMapping.mappings[mapping]);
                if (fs.existsSync(destination)) continue;

                let source = replaceAliases(mapping);

                tasks.push(getTask(source, destination, false));
            }
        }
    }

    if (resourceMapping.tailwind) {
        for (let mapping in resourceMapping.tailwind) {
            if (resourceMapping.tailwind.hasOwnProperty(mapping)) {
                let tailwindElement = resourceMapping.tailwind[mapping];
                let destinationPath, configPath;

                if (Array.isArray(tailwindElement)) {
                    destinationPath = tailwindElement[0];
                    configPath = tailwindElement[1];
                } else {
                    destinationPath = tailwindElement;
                    configPath = './tailwind.config.js';
                }

                let destination = replaceAliases(destinationPath);
                if (fs.existsSync(destination)) continue;

                let source = replaceAliases(mapping);

                tasks.push(getTailwindTask(source, destination, configPath));
            }
        }
    }

    return waitAll(tasks);
}

function buildDev() {
    resourceMapping = normalizeResourceMapping(buildResourceMapping(rootPath));

    cleanDirsAndFiles(resourceMapping.clean);

    let tasks = [];

    if (resourceMapping.mappings) {
        for (let mapping in resourceMapping.mappings) {
            if (resourceMapping.mappings.hasOwnProperty(mapping)) {
                let destination = replaceAliases(resourceMapping.mappings[mapping]);
                if (fs.existsSync(destination)) continue;

                let source = replaceAliases(mapping);

                tasks.push(getTask(source, destination, false));

                let watcher = watch(source);

                watcher.on('change', function (path, stats) {
                    console.log(`${path} updated`);

                    getTask(source, destination, false);
                });
            }
        }
    }

    if (resourceMapping.tailwind) {
        for (let mapping in resourceMapping.tailwind) {
            if (resourceMapping.tailwind.hasOwnProperty(mapping)) {
                let tailwindElement = resourceMapping.tailwind[mapping];
                let destinationPath, configPath;

                if (Array.isArray(tailwindElement)) {
                    destinationPath = tailwindElement[0];
                    configPath = tailwindElement[1];
                } else {
                    destinationPath = tailwindElement;
                    configPath = './tailwind.config.js';
                }

                let destination = replaceAliases(destinationPath);
                if (fs.existsSync(destination)) continue;

                let source = replaceAliases(mapping);

                tasks.push(getTailwindTask(source, destination, configPath));

                let watcher = watch(source);

                watcher.on('change', function (path, stats) {
                    console.log(`${path} updated`);

                    getTailwindTask(source, destination, configPath);
                });
            }
        }
    }

    return waitAll(tasks);
}


exports.build = build;
exports.buildDev = buildDev;
exports.buildStyles = buildStyles;
exports.watchStyles = watchStyles;

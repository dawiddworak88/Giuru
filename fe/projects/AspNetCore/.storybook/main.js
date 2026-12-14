const path = require("path");

/** @type { import('@storybook/react-webpack5').StorybookConfig } */
module.exports = {
  stories: ["../src/**/*.stories.js"],

  addons: [
    "@storybook/addon-links",
    "@storybook/addon-webpack5-compiler-swc",
    "@storybook/addon-docs"
  ],

  framework: {
    name: "@storybook/react-webpack5",
    options: {
      builder: {},
    },
  },

  webpackFinal: async (config) => {
    // Files in fe/shared sit outside this package, so bare imports such as "react"
    // must be resolved from this project's node_modules (same as webpack.config.js).
    config.resolve.modules = [
      path.resolve(__dirname, "../node_modules"),
      "node_modules",
    ];

    config.module.rules.push({
      test: /\.(scss|sass)$/,
      use: [
        "style-loader",
        "css-loader",
        "postcss-loader",
        "sass-loader",
      ],
      include: path.resolve(__dirname, "../"),
    });
    return config;
  },

  typescript: {
    reactDocgen: "react-docgen-typescript"
  }
};
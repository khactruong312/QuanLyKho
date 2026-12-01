// Nạp nguyên cấu hình mẫu; content được truyền riêng bằng CLI.
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");
const sandbox = { tailwind: {} };
vm.runInNewContext(fs.readFileSync(path.join(__dirname, "tailwind.reference.js"), "utf8"), sandbox);
module.exports = sandbox.tailwind.config;

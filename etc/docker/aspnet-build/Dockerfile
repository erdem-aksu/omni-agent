FROM mcr.microsoft.com/dotnet/sdk:11.0-resolute AS build

RUN curl -o- https://raw.githubusercontent.com/nvm-sh/nvm/v0.40.1/install.sh | bash \
    && export NVM_DIR="$HOME/.nvm" \
    && [ -s "$NVM_DIR/nvm.sh" ] && \. "$NVM_DIR/nvm.sh" \
    && nvm install 20.19 \
    && nvm use 20.19 \
    && npm install -g yarn

RUN rm -rf /var/lib/apt/lists/*

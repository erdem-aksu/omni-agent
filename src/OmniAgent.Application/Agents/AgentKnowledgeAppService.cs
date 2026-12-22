using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using CommunityToolkit.VectorData.Qdrant;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.VectorData;
using Microsoft.SemanticKernel;
using OmniAgent.Agents.Providers;
using OmniAgent.Data;
using OmniAgent.Helpers;
using OmniAgent.Permissions;
using OmniAgent.SemanticKernel.HuggingFace;
using Qdrant.Client;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Users;

namespace OmniAgent.Agents;

public class AgentKnowledgeAppService : OmniAgentAppService, IAgentKnowledgeAppService
{
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<AgentKnowledge, Guid> _agentKnowledgeRepository;
    private readonly IStringEncryptionService _stringEncryptionService;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly AgentModelProviderValidator _agentModelProviderValidator;

    public AgentKnowledgeAppService(
        IRepository<Agent, Guid> agentRepository,
        IRepository<AgentKnowledge, Guid> agentKnowledgeRepository,
        IStringEncryptionService stringEncryptionService,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        AgentModelProviderValidator agentModelProviderValidator)
    {
        _agentRepository = agentRepository;
        _agentKnowledgeRepository = agentKnowledgeRepository;
        _stringEncryptionService = stringEncryptionService;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _agentModelProviderValidator = agentModelProviderValidator;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<GridPagedResultDto<AgentKnowledgeListDto>> GetKnowledgesGridPagedListAsync(Guid agentId, GridPagedResultRequestDto input)
    {
        var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
        var userId = CurrentUser.GetId();

        return await _agentKnowledgeRepository.ToPagedResultAsync<AgentKnowledge, AgentKnowledgeListDto>(
            input,
            AppObjectMapper,
            query: q => q.Where(x => x.AgentId == agentId && (hasPermission || x.Agent.UserId == userId))
        );
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<AgentKnowledgeDto> GetKnowledgeAsync(Guid id)
    {
        var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
        var userId = CurrentUser.GetId();

        var entity = await _agentKnowledgeRepository.GetAsync(
            x => x.Id == id && (hasPermission || x.Agent.UserId == userId)
        );

        return ObjectMapper.Map<AgentKnowledge, AgentKnowledgeDto>(entity);
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task UpsertKnowledgeAsync(AgentKnowledgeUpsertDto input)
    {
        var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
        var userId = CurrentUser.GetId();

        var entity = input.Id.HasValue
            ? await _agentKnowledgeRepository.GetAsync(
                x => x.Id == input.Id && (hasPermission || x.Agent.UserId == userId)
            )
            : new AgentKnowledge(GuidGenerator.Create());

        var agentId = input.Id.HasValue ? entity.AgentId : input.AgentId;
        var agent = await AsyncExecuter.FirstOrDefaultAsync(
                        (await _agentRepository.GetQueryableAsync())
                        .AsNoTracking()
                        .Include(a => a.ModelConfig)
                        .Where(x => x.Id == agentId && (hasPermission || x.UserId == userId))
                    )
                    ?? throw new EntityNotFoundException(typeof(Agent), agentId);

        entity.SetConcurrencyStampIfNotNull(input.ConcurrencyStamp);

        var oldContent = entity.Content;
        ObjectMapper.Map(input, entity);

        if (agent.ModelConfig.EmbeddingType == null || agent.ModelConfig.EmbeddingModel.IsNullOrEmpty())
        {
            throw new UserFriendlyException(L["AgentEmbeddingModelNotSet"]);
        }

        var content = ResolveKnowledgeContent(input);

        if (input.Id.HasValue && content == oldContent)
        {
            await _agentKnowledgeRepository.UpdateAsync(entity);

            return;
        }

        if (string.IsNullOrEmpty(content))
        {
            throw new UserFriendlyException(L["KnowledgeContentCannotBeEmpty"]);
        }

        if (content.Length > 65536)
        {
            throw new UserFriendlyException(L["Validation:ContentTooLong", 65536]);
        }

        var (embeddingGenerator, vectorCollection) = await CreateEmbeddingGeneratorAndVectorCollectionAsync(agent);

        await vectorCollection.EnsureCollectionExistsAsync();

        if (input.Id.HasValue)
        {
            var keysToDelete = Enumerable.Range(0, entity.ChunkSize)
                .Select(i => (object) GenerateVectorChunkKey(entity.Id, i))
                .ToList();

            await vectorCollection.DeleteAsync(keysToDelete);
        }

        entity.ChunkSize = await EmbedChunksAsync(vectorCollection, embeddingGenerator, entity.Id, content);

        entity.Content = content;
        entity.VectorSize = agent.ModelConfig.EmbeddingDimension;

        if (input.Id.HasValue)
        {
            await _agentKnowledgeRepository.UpdateAsync(entity);
        }
        else
        {
            await _agentKnowledgeRepository.InsertAsync(entity);
        }

        await CurrentUnitOfWork!.SaveChangesAsync();
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task RebuildKnowledgesAsync(Guid agentId)
    {
        var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
        var userId = CurrentUser.GetId();

        var agent = await AsyncExecuter.FirstOrDefaultAsync(
                        (await _agentRepository.GetQueryableAsync())
                        .AsNoTracking()
                        .Include(a => a.ModelConfig)
                        .Where(x => x.Id == agentId && (hasPermission || x.UserId == userId))
                    )
                    ?? throw new EntityNotFoundException(typeof(Agent), agentId);

        var knowledges = await _agentKnowledgeRepository.GetListAsync(x => x.AgentId == agentId);

        if (knowledges.Count == 0)
        {
            throw new UserFriendlyException(L["NoKnowledgeToReload"]);
        }

        if (agent.ModelConfig.EmbeddingType == null || agent.ModelConfig.EmbeddingModel.IsNullOrEmpty())
        {
            throw new UserFriendlyException(L["AgentEmbeddingModelNotSet"]);
        }

        var (embeddingGenerator, vectorCollection) = await CreateEmbeddingGeneratorAndVectorCollectionAsync(agent);

        try
        {
            await vectorCollection.EnsureCollectionDeletedAsync();
        }
        catch
        {
            // ignored
        }

        await vectorCollection.EnsureCollectionExistsAsync();

        foreach (var knowledge in knowledges)
        {
            knowledge.ChunkSize = await EmbedChunksAsync(vectorCollection, embeddingGenerator, knowledge.Id, knowledge.Content);
            knowledge.VectorSize = agent.ModelConfig.EmbeddingDimension;
        }

        await _agentKnowledgeRepository.UpdateManyAsync(knowledges);

        await CurrentUnitOfWork!.SaveChangesAsync();
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task DeleteKnowledgeAsync(Guid id)
    {
        var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
        var userId = CurrentUser.GetId();

        var entity = await _agentKnowledgeRepository.GetAsync(
            x => x.Id == id && (hasPermission || x.Agent.UserId == userId)
        );

        var agent = await AsyncExecuter.FirstOrDefaultAsync(
                        (await _agentRepository.GetQueryableAsync())
                        .AsNoTracking()
                        .Include(a => a.ModelConfig)
                        .Where(x => x.Id == entity.AgentId && (hasPermission || x.UserId == userId))
                    )
                    ?? throw new EntityNotFoundException(typeof(Agent), entity.AgentId);

        var vectorCollection = CreateVectorCollection(agent);

        var keysToDelete = Enumerable.Range(0, entity.ChunkSize)
            .Select(i => (object) GenerateVectorChunkKey(entity.Id, i))
            .ToList();

        await vectorCollection.DeleteAsync(keysToDelete);

        await _agentKnowledgeRepository.DeleteAsync(entity);
    }

    private string ResolveKnowledgeContent(AgentKnowledgeUpsertDto input)
    {
        var content = input.Content;
        if (input.File != null)
        {
            var fileType = Path.GetExtension(input.FileName)?.ToLowerInvariant() switch
            {
                ".pdf" => "application/pdf",
                ".txt" => "text/plain",
                ".md" => "text/plain",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                _ => throw new UserFriendlyException(L["UnsupportedFileType"])
            };

            if (fileType == "text/plain" && input.File.Length > 65536 * 4)
            {
                throw new UserFriendlyException(L["Validation:ContentTooLong", 65536]);
            }

            content = DocumentProcessingHelper.ExtractTextFromFile(input.File, fileType);
        }

        return content ?? string.Empty;
    }

    private async Task<IEmbeddingGenerator<string, Embedding<float>>> CreateEmbeddingGeneratorAsync(Agent agent)
    {
        var builder = Kernel.CreateBuilder();

        var httpClient = _httpClientFactory.CreateClient("ModelProviderEmbedding");

        var embeddingApiKey = _stringEncryptionService.Decrypt(agent.ModelConfig.EmbeddingApiKey);
        var embeddingModel = Check.NotNullOrWhiteSpace(agent.ModelConfig.EmbeddingModel, nameof(agent.ModelConfig.EmbeddingModel));

#pragma warning disable SKEXP0001, SKEXP0010, SKEXP0020, SKEXP0070
        switch (agent.ModelConfig.EmbeddingType)
        {
            case AgentModelProviderIds.OpenAI:
            {
                Check.NotNullOrWhiteSpace(embeddingApiKey, nameof(embeddingApiKey));
                builder.AddOpenAIEmbeddingGenerator(embeddingModel, embeddingApiKey, httpClient: httpClient);
                break;
            }
            case AgentModelProviderIds.AzureOpenAI:
            {
                Check.NotNullOrWhiteSpace(embeddingApiKey, nameof(embeddingApiKey));
                Check.NotNullOrWhiteSpace(agent.ModelConfig.EmbeddingEndpoint, nameof(agent.ModelConfig.EmbeddingEndpoint));
                builder.AddAzureOpenAIEmbeddingGenerator(deploymentName: null!, endpoint: agent.ModelConfig.EmbeddingEndpoint, modelId: embeddingModel, apiKey: embeddingApiKey, httpClient: httpClient);
                break;
            }
            case AgentModelProviderIds.HuggingFace:
            {
                Check.NotNullOrWhiteSpace(embeddingApiKey, nameof(embeddingApiKey));
                var endpoint = Uri.TryCreate(agent.ModelConfig.EmbeddingEndpoint, UriKind.Absolute, out var endpointUri)
                    ? endpointUri
                    : null;
                builder.AddHuggingFaceRouterEmbeddingGenerator(embeddingModel, endpoint: endpoint, apiKey: embeddingApiKey, httpClient: httpClient);
                break;
            }
            case AgentModelProviderIds.Mistral:
            {
                Check.NotNullOrWhiteSpace(embeddingApiKey, nameof(embeddingApiKey));
                var endpoint = Uri.TryCreate(agent.ModelConfig.EmbeddingEndpoint, UriKind.Absolute, out var endpointUri)
                    ? endpointUri
                    : null;
                builder.AddMistralEmbeddingGenerator(embeddingModel, embeddingApiKey, endpoint: endpoint, httpClient: httpClient);
                break;
            }
            case AgentModelProviderIds.Ollama:
            {
                var endpoint = Uri.TryCreate(agent.ModelConfig.EmbeddingEndpoint, UriKind.Absolute, out var endpointUri)
                    ? endpointUri
                    : null;
                Check.NotNull(endpoint, nameof(agent.ModelConfig.EmbeddingEndpoint));
                httpClient.BaseAddress = endpoint;
                builder.AddOllamaEmbeddingGenerator(embeddingModel, httpClient: httpClient);
                break;
            }
            default:
            {
                var definition = await _agentModelProviderValidator.ResolveDefinitionAsync(agent.ModelConfig.EmbeddingType);

                if (definition?.ProtocolKind != AgentModelProtocolIds.OpenAICompatible)
                {
                    throw new ArgumentOutOfRangeException();
                }

                if (Uri.TryCreate(agent.ModelConfig.EmbeddingEndpoint ?? definition.DefaultEndpoint, UriKind.Absolute, out var endpointUri))
                {
                    httpClient.BaseAddress = endpointUri;
                }

                builder.AddOpenAIEmbeddingGenerator(embeddingModel, embeddingApiKey ?? "not-needed", httpClient: httpClient);
                break;
            }
        }

        var kernel = builder.Build();

        var embeddingGenerator = kernel.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>();

        return embeddingGenerator;
    }

    private QdrantDynamicCollection CreateVectorCollection(Agent agent)
    {
        var qdrantClient = new QdrantClient(new Uri(_configuration["Qdrant:Endpoint"]!));
        var vectorStore = new QdrantVectorStore(qdrantClient, ownsClient: false);

        var collectionDefinition = new VectorStoreCollectionDefinition
        {
            Properties = new List<VectorStoreProperty>
            {
                new VectorStoreKeyProperty("Id", typeof(Guid)),
                new VectorStoreDataProperty("Text", typeof(string)),
                new VectorStoreVectorProperty("Embedding", typeof(ReadOnlyMemory<float>), agent.ModelConfig.EmbeddingDimension)
            }
        };

        var vectorCollection = vectorStore.GetDynamicCollection($"agent-{agent.Id}", collectionDefinition);

        return vectorCollection;
    }

    private async Task<(IEmbeddingGenerator<string, Embedding<float>> EmbeddingGenerator, QdrantDynamicCollection VectorCollection)> CreateEmbeddingGeneratorAndVectorCollectionAsync(Agent agent)
    {
        var embeddingGenerator = await CreateEmbeddingGeneratorAsync(agent);
        var vectorCollection = CreateVectorCollection(agent);

        return (embeddingGenerator, vectorCollection);
    }

    private async Task<int> EmbedChunksAsync(QdrantDynamicCollection vectorCollection, IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator, Guid knowledgeId, string content)
    {
        var chunks = DocumentProcessingHelper.ChunkText(content);
        try
        {
            var records = new List<Dictionary<string, object?>>(chunks.Count);

            for (var i = 0; i < chunks.Count; i++)
            {
                var embedding = (await embeddingGenerator.GenerateAsync(chunks[i])).Vector;

                records.Add(
                    new Dictionary<string, object?>
                    {
                        ["Id"] = GenerateVectorChunkKey(knowledgeId, i),
                        ["Text"] = chunks[i],
                        ["Embedding"] = embedding
                    }
                );
            }

            if (records.Count > 0)
            {
                await vectorCollection.UpsertAsync(records);
            }
        }
        catch (Exception e)
        {
            throw new UserFriendlyException(e.Message);
        }

        return chunks.Count;
    }

    private static Guid GenerateVectorChunkKey(Guid entityId, int chunkIndex)
    {
        var guidBytes = entityId.ToByteArray();
        var chunkBytes = BitConverter.GetBytes((ushort) chunkIndex);
        Array.Copy(chunkBytes, 0, guidBytes, 8, 2);
        return new Guid(guidBytes);
    }
}